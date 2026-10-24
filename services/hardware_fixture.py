"""Offline process double. Never imports an SDK or opens a network connection."""
import json
import sys
import time

generation = instance = mode = robot = None
sequence = 0
owned = False
powered = True
power_request = None
standing = False
lease_healthy = True
READ_ONLY_MODES = {'readonly', 'startup-failure', 'startup-legacy-rejection', 'startup-delayed'}
FAILED_STARTUP_MODES = {'startup-failure', 'startup-legacy-rejection'}

def emit(kind, **fields):
    event = dict(protocol=1, generation=generation, kind=kind)
    event.update(fields)
    print(json.dumps(event), flush=True)

def state():
    global sequence
    sequence += 1
    emit('state', instance=instance, version='fixture-v1', sequence=sequence,
         age_seconds=0, position=0, capability=mode not in READ_ONLY_MODES,
         control_ready=(owned and powered) or robot == 'reachy', control_owned=owned,
         power_on_allowed=owned and not powered and mode in {'power-on','power-stop','stand-only'},
         acquire_allowed=robot=='spot' and not owned and mode not in READ_ONLY_MODES,
         pitch_allowed=mode!='pitch-gate' or standing,
         fault_test_allowed=mode=='lease-loss' and owned and not powered and lease_healthy,
         summary='Offline transport fixture: ' + mode)

for line in sys.stdin:
    data = json.loads(line)
    op = data['op']
    if op == 'connect':
        generation, instance, mode, robot = data['generation'], data['instance'], data['host'], data['robot']
        powered = mode not in {'power-on','power-stop','stand-only','lease-loss'}
        if mode == 'stale':
            generation = '0' * 32
        if mode == 'startup-failure':
            emit('startup', result='Running', stage='directory', code='starting')
            time.sleep(.1)
            emit('startup', result='Failed', stage='directory', code='rpc_timeout',
                 message='fixture-private detail must not reach the UI')
        elif mode == 'startup-legacy-rejection':
            emit('result', request='', result='Rejected',
                 message='fixture-private legacy rejection must not reach the UI')
        elif mode == 'startup-delayed':
            # A late callback from another generation must not fail this connection.
            emit('startup', generation='0' * 32, result='Failed', stage='directory', code='rpc_timeout')
            emit('startup', result='Running', stage='authentication', code='starting')
            time.sleep(.15)
            emit('startup', result='Running', stage='time_sync', code='starting')
            time.sleep(.45)
            state()
        else:
            state()
    elif op == 'poll':
        if mode not in FAILED_STARTUP_MODES:
            state()
    elif op == 'acquire':
        if mode in READ_ONLY_MODES:
            raise SystemExit('Read-only fixture received an unexpected control request.')
        owned = True
        state()
    elif op == 'power_on':
        if robot != 'spot' or not owned or powered or mode not in {'power-on','power-stop','stand-only'}:
            raise SystemExit('Unexpected fixture power command.')
        power_request = data['request']
        emit('result', request=power_request, result='Accepted')
        if mode in {'power-on','stand-only'}:
            powered = True
            state()
            emit('result', request=power_request, result='Completed')
    elif op == 'move':
        if mode=='stand-only' and data.get('preset')!='stand':
            raise SystemExit('Stand-only scope received a custom pose.')
        if mode in READ_ONLY_MODES:
            raise SystemExit('Read-only fixture received an unexpected motion request.')
        owned = True
        emit('result', request=data['request'], result='Accepted')
        if mode=='pitch-gate':
            standing=True
            emit('result',request=data['request'],result='Completed')
            state()
        if mode == 'crash':
            sys.exit(0)
    elif op == 'test_lease_loss':
        if mode!='lease-loss' or not owned or powered or not lease_healthy:
            raise SystemExit('Unexpected lease interruption.')
        lease_healthy=False
        emit('error',request=data['request'],result='Failed')
    elif op == 'stop':
        if mode == 'power-stop' and power_request:
            emit('result', request=power_request, result='Completed')
        if mode == 'delayed':
            time.sleep(.15)
        emit('result', request=data['request'], result='StopVerified' if owned or robot == 'reachy' and mode not in READ_ONLY_MODES else 'ReadOnlyClosed')
        if mode == 'stale':
            sys.exit(0)  # A robot-free fixture with no acquired control owns no external state.
    elif op == 'release':
        if mode == 'release-failure':
            emit('error', request=data['request'], message='Release unresolved.')
        else:
            emit('released', request=data['request'])
        sys.exit(0)
