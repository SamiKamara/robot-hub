"""Real manual bridge with synthetic SDK and denied networking for package tests."""
import json
from pathlib import Path
import socket
import sys
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'HardwareBridges'))
from spot_manual import SpotManualBridge
from test_spot_manual import ManualFake

def blocked(*args,**kwargs): raise AssertionError('Networking forbidden in manual fixture')
socket.socket=blocked
sdk=ManualFake();sdk.command_complete=True
bridge=SpotManualBridge(sdk_factory=lambda:sdk)
for line in sys.stdin:
    msg=json.loads(line)
    if bridge.stopped:
        sdk.stop_complete=True;sdk.data.update(powered=False,power_off=True)
    rows=bridge.handle(msg)
    for row in rows:print(json.dumps(row,allow_nan=False),flush=True)
    if any(row.get('kind')=='released' for row in rows):break
