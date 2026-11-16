"""Real manual bridge with synthetic SDK and denied networking for package tests."""
import json
from pathlib import Path
import socket
import sys
from unittest.mock import patch
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'HardwareBridges'))
from bosdyn.client.exceptions import TimedOutError
from spot_manual import SpotManualBridge
from test_spot_manual import ManualFake

def blocked(*args,**kwargs): raise AssertionError('Networking forbidden in manual fixture')
socket.socket=blocked
sdk=ManualFake();sdk.command_complete=True
bridge=SpotManualBridge(sdk_factory=lambda:sdk)
pause_polls = 0
pause_tested = False
for line in sys.stdin:
    msg=json.loads(line)
    if bridge.stopped:
        sdk.stop_complete=True;sdk.data.update(powered=False,power_off=True)
    if msg.get('op') == 'poll' and pause_polls:
        with patch.object(sdk, 'sample', side_effect=TimedOutError(None, 'Synthetic timeout')):
            rows=bridge.handle(msg)
        pause_polls -= 1
    else:
        rows=bridge.handle(msg)
    if not pause_tested and msg.get('op')=='manual' and any(row.get('result')=='Completed' for row in rows):
        pause_polls = 3
        pause_tested = True
    if any(row.get('message')=='Dance completed. Spot is standing.' for row in rows):
        sdk.dance_client=None
        sdk.dance_status='Built-in dance available.'
    for row in rows:print(json.dumps(row,allow_nan=False),flush=True)
    if any(row.get('kind')=='released' for row in rows):break
