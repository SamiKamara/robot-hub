"""Prepared P09 profiles. Values are software policies, never measured acceptance.

Review binds the complete configuration. H2 acceptance is separately bound to the
same digest; an operator trial does not require a circular prior H2 pass.
"""
import hashlib
import json
import math

REACHY_ACTIONS = ('elbow-preset', 'shoulder_mobility', 'side_reach',
                  'alternating_elbows', 'front_reach', 'celebrate')
SPOT_ACTIONS = ('left', 'center', 'right', 'walk-1', 'walk-2', 'walk-3',
                'pushups-1', 'pushups-2', 'pushups-3', 'body-demo', 'celebrate')


class ProfileError(Exception):
    pass


def finite(value):
    return type(value) in (int, float) and math.isfinite(value)


def digest(raw):
    if '_source' in raw:
        return hashlib.sha256((raw['_source']+'\n'+raw['_hardware_source']).encode()).hexdigest()
    payload = {k: v for k, v in raw.items() if k not in ('review_digest', 'accepted_digest', 'accepted_actions', 'operator_trial')}
    return hashlib.sha256(json.dumps(payload, sort_keys=True, separators=(',', ':'), allow_nan=False).encode()).hexdigest()


def load_wire(text, hardware):
    raw=json.loads(text)
    if 'configuration_json' not in raw:
        return raw  # SDK doubles and command-line profile preparation use the same validator.
    source, hardware_source=raw['configuration_json'],raw['hardware_json']
    if json.loads(hardware_source)!=hardware:
        raise ProfileError('Hardware identity/stop policy changed. Review the affected trainer profile.')
    profile=json.loads(source)
    profile.update(_source=source,_hardware_source=hardware_source,
        review_digest=raw.get('review_digest'),operator_trial=raw.get('operator_trial'),
        accepted_digest=raw.get('accepted_digest'),accepted_actions=raw.get('accepted_actions',[]))
    return profile


def validate(raw, robot):
    if not isinstance(raw, dict) or raw.get('schema') != 1 or raw.get('robot') != robot:
        raise ProfileError('Select a matching prepared trainer profile.')
    if raw.get('review_digest') != digest(raw):
        raise ProfileError('Trainer configuration changed or is unreviewed. Review the affected profile.')
    if type(raw.get('operator_trial')) is not bool or not raw.get('context'):
        raise ProfileError('Record the operating context and operator/participant mode.')
    for key in ('freshness', 'timeout', 'tolerance', 'stop_tolerance', 'stop_interval'):
        if not finite(raw.get(key)) or raw[key] <= 0:
            raise ProfileError('Finite positive monitoring and stop criteria are required.')
    if not .1 <= raw['freshness'] <= 5 or not 1 <= raw['timeout'] <= 120 or not .05 <= raw['stop_interval'] <= 1:
        raise ProfileError('Trainer monitoring policy exceeds protocol bounds.')
    if type(raw.get('stop_samples')) is not int or not 3 <= raw['stop_samples'] <= 20:
        raise ProfileError('Review three to twenty distinct stable samples.')
    if not isinstance(raw.get('accepted_actions', []), list):
        raise ProfileError('Invalid per-action physical acceptance list.')
    if robot=='spot':
        from spot_layout import Layout
        Layout((0.,0.,0.),raw.get('stations',{}))
        body=raw.get('body',{})
        if not isinstance(body,dict) or not all(finite(body.get(k)) for k in ('lower_height','celebration_pitch','height_rate','pitch_rate','height_tolerance')):
            raise ProfileError('Review the supported body routine calibration.')
        if not (-.15<=body['lower_height']<0 and 0<body['celebration_pitch']<=.1 and 0<body['height_rate']<=.05 and
                0<body['pitch_rate']<=.05 and 0<body['height_tolerance']<abs(body['lower_height'])/2):
            raise ProfileError('Body routine exceeds the bounded operator policy.')
        allow_unknown=body.get('allow_unknown_pushups',False)
        if type(allow_unknown) is not bool:
            raise ProfileError('Unknown-cell policy for push-ups must be true or false.')
        if allow_unknown and not (raw['operator_trial'] and raw['stations'].get('mode')=='native_fixed_40cm'
                                  and body['lower_height']>=-.05 and body['height_rate']<=.02):
            raise ProfileError('Push-ups with unknown cells require the fixed 40 cm operator profile, at most 5 cm of lowering and 2 cm/s.')
    return raw


def admitted(profile, action):
    actions = REACHY_ACTIONS if profile['robot'] == 'reachy' else SPOT_ACTIONS
    return action in actions and (profile['operator_trial'] or
        profile.get('accepted_digest') == digest(profile) and action in profile.get('accepted_actions', []))
