"""Offline process double. Never imports an SDK or opens a network connection."""
import json
import sys
import time

generation = instance = mode = robot = None
sequence = 0
owned = False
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
         control_ready=owned or robot == 'reachy', control_owned=owned, summary='Offline transport fixture: ' + mode)

for line in sys.stdin:
    data = json.loads(line)
    op = data['op']
    if op == 'connect':
        generation, instance, mode, robot = data['generation'], data['instance'], data['host'], data['robot']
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
    elif op == 'move':
        if mode in READ_ONLY_MODES:
            raise SystemExit('Read-only fixture received an unexpected motion request.')
        owned = True
        emit('result', request=data['request'], result='Accepted')
        if mode == 'crash':
            sys.exit(0)
    elif op == 'stop':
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
