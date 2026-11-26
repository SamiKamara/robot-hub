"""Real bridges/discovery with injected physical NIC/TCP/RPC doubles. No sockets."""
import json
from pathlib import Path
import socket
import sys
import time
from functools import partial
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'HardwareBridges'))
import numpy
from bosdyn.client.math_helpers import SE3Pose
import wired_discovery
import reachy_bridge
import spot_bridge
from reachy_tests import Clock,FakeClient
from test_spot_bridge import FakeSDK

def forbidden(*args,**kwargs):raise RuntimeError('Sockets disabled in Ethernet fixture.')
socket.socket=forbidden
clock=Clock();bridge=None;selected=False;polls=0;mode='';robot=''
def choose(robot_id,saved,plan,probe,**kwargs):
    source='169.254.42.2' if robot_id=='reachy' else '10.0.0.2'
    def route(host,port):return '192.168.80.2' if mode=='route-loss' and selected else source
    primary='169.254.42.1' if robot_id=='reachy' else '10.0.0.3'
    second='169.254.42.3' if robot_id=='reachy' else '10.0.0.4'
    if robot_id=='reachy' and 'resolve' in kwargs:
        if mode=='boot-retry':
            primary='169.254.42.7'
            kwargs['resolve']=lambda *_: {source:[primary]}
        else:
            kwargs['resolve']=lambda *_: {}
    return wired_discovery.select(robot_id,saved,plan,
        lambda h,p:False if mode in ('no-match','cancel-boot','pinned-no-match') else h in ((primary,second) if mode=='ambiguous' else (primary,)) and probe(h,p),
        route=route,tcp=lambda *args:True,**kwargs)
reachy_bridge.select=choose;spot_bridge.select=choose
reachy_bridge.ETHERNET_BOOT_SECONDS=reachy_bridge.ETHERNET_SEARCH_SECONDS  # Collapse the no-match fallback wait.
for line in sys.stdin:
    msg=json.loads(line)
    if bridge is None:
        robot=msg['robot'];mode=msg['host']
        if robot=='reachy':
            if mode in ('boot-retry','cancel-boot','pinned-late-cable'):
                # Exercise the production reader thread, network updates and STOP.
                from reachy_trainer import ReachyTrainerBridge
                reachy_bridge.ETHERNET_BOOT_SECONDS=120.0
                reachy_bridge.ETHERNET_RETRY_SECONDS=.15
                class WallClock:
                    now=property(lambda _:time.time())
                    def __call__(self):
                        return self.now
                factory=partial(ReachyTrainerBridge,client_factory=lambda _:FakeClient('unused',WallClock()),wall=time.time)
                class ReplayInput:
                    first = line
                    stream = sys.stdin
                    def readline(self, size):
                        if self.first:
                            initial,self.first=self.first,None
                            return initial
                        return self.stream.readline(size)
                raise SystemExit(reachy_bridge.main(factory,ReplayInput()))
            bridge=reachy_bridge.ReachyBridge(lambda _:FakeClient('unused',clock),clock=clock,wall=clock)
        else:
            sdk=FakeSDK();sdk.ethernet_probe=lambda h,p,profile:True
            bridge=spot_bridge.SpotBridge(lambda:sdk,clock=clock)
    if msg.get('op')=='poll':polls+=1
    clock.advance()
    rows=bridge.process(msg) if robot=='reachy' else bridge.handle(msg)
    if msg.get('op')=='connect':selected=True
    for row in rows:print(json.dumps(row,allow_nan=False),flush=True)
    if any(r.get('kind')=='released' for r in rows):break
