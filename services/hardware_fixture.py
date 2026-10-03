"""Offline process double. Never imports an SDK or opens a network connection."""
import json
import sys
import time

generation = instance = mode = robot = None
sequence = 0
owned = False

def emit(kind, **fields):
    print(json.dumps(dict(protocol=1, generation=generation, kind=kind, **fields)), flush=True)

def state():
    global sequence
    sequence += 1
    emit('state', instance=instance, version='fixture-v1', sequence=sequence,
         age_seconds=0, position=0, capability=mode != 'readonly',
         control_ready=owned or robot == 'reachy', control_owned=owned, summary='Offline transport fixture: ' + mode)

for line in sys.stdin:
    data = json.loads(line)
    op = data['op']
    if op == 'connect':
        generation, instance, mode, robot = data['generation'], data['instance'], data['host'], data['robot']
        if mode == 'stale':
            generation = '0' * 32
        state()
    elif op == 'poll':
        state()
    elif op == 'acquire':
        owned = True
        state()
    elif op == 'move':
        owned = True
        emit('result', request=data['request'], result='Accepted')
        if mode == 'crash':
            sys.exit(0)
    elif op == 'stop':
        if mode == 'delayed':
            time.sleep(.15)
        emit('result', request=data['request'], result='StopVerified' if owned or robot == 'reachy' and mode != 'readonly' else 'ReadOnlyClosed')
        if mode == 'stale':
            sys.exit(0)  # A robot-free fixture with no acquired control owns no external state.
    elif op == 'release':
        if mode == 'release-failure':
            emit('error', request=data['request'], message='Release unresolved.')
        else:
            emit('released', request=data['request'])
        sys.exit(0)
