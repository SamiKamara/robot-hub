"""Packaged real trainer bridge with synthetic SDK readback. No network permitted.

Python/SDK dependencies are explicitly selected by the test runner. This process
is never registered as a production robot provider and never reads saved secrets.
"""
import json
from pathlib import Path
import socket
import sys
import time

sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'HardwareBridges'))
# Native imports precede stdin and no secondary reader is needed for this fixture.
import numpy  # noqa: F401
from bosdyn.client.math_helpers import SE3Pose  # noqa: F401
from test_trainers import Clock, ReachyFake, SpotFake
from reachy_trainer import ReachyTrainerBridge
from spot_trainer import SpotTrainerBridge

def forbidden(*args,**kwargs):raise RuntimeError('Network is disabled in the packaged trainer fixture.')
socket.socket=forbidden
clock=Clock()
bridge=None
sdk=None
for line in sys.stdin:
    message=json.loads(line)
    if bridge is None:
        if message.get('robot')=='reachy':
            client=ReachyFake(clock)
            client.goals['l_elbow_pitch']=-.16
            bridge=ReachyTrainerBridge(lambda _:client,clock=clock,wall=clock)
        else:
            sdk=SpotFake()
            sdk.data.update(powered=False,power_off=True)
            sdk.power_complete=True;sdk.command_complete=True
            bridge=SpotTrainerBridge(lambda:sdk,clock=clock)
    if sdk:
        if sdk.alive and sdk.power_complete and bridge.power_action is not None:
            sdk.data.update(powered=True,power_off=False)
        if sdk.goal and bridge.work and not bridge.holding:
            import math
            pose=sdk.data['pose'];dx,dy=sdk.goal[0]-pose.x,sdk.goal[1]-pose.y
            distance=math.hypot(dx,dy)
            if distance:
                scale=min(.06/distance,1);pose.x+=dx*scale;pose.y+=dy*scale
        if sdk.bodies and bridge.work and not bridge.holding:
            height,pitch=sdk.bodies[-1];sdk.data['pose'].z=.5+height;sdk.data['position']=pitch
        if bridge.stopped:
            sdk.stop_complete=True;sdk.data.update(powered=False,power_off=True)
    clock.step()
    if message.get('op','').startswith('speech_gesture_') and 'deadline' in message:
        # Translate the remaining host lease to the synthetic SDK clock.
        message['deadline']=clock()+message['deadline']-time.time()
    rows=bridge.process(message) if isinstance(bridge,ReachyTrainerBridge) else bridge.handle(message)
    for row in rows:
        print(json.dumps(row,allow_nan=False),flush=True)
    if any(r.get('kind')=='released' for r in rows):break
