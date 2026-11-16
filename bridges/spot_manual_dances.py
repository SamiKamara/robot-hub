"""Fixed native Spot dances for the Manual Control session."""
from typing import NamedTuple


class DanceDrive(NamedTuple):
    duration: float
    forward: float = 0
    left: float = 0
    turn: float = 0


class DancePose(NamedTuple):
    duration: float
    roll: float = 0
    pitch: float = 0
    yaw: float = 0
    height: float = 0


def built_in_dance(lateral, angular):
    left = DanceDrive(.8, left=.5 * lateral)
    right = DanceDrive(.8, left=-.5 * lateral)
    lean_left = DancePose(.8, roll=.08, pitch=-.06)
    lean_right = DancePose(.8, roll=-.08, pitch=-.06)
    quick_left = left._replace(duration=.4)
    quick_right = right._replace(duration=.4)
    return (
        left, lean_left, right, lean_right, quick_left, quick_right,
        left, lean_left, right, lean_right, quick_left, quick_right,
        DancePose(.8, roll=.08, pitch=.05),
        DancePose(.8, roll=-.08, pitch=.05),
        DancePose(.8, roll=-.08, pitch=-.05),
        DancePose(.8, roll=.08, pitch=-.05),
        DanceDrive(1.2, turn=.6 * angular),
    )


def fun_dance_v3(linear, angular):
    """Movement order and pose values from the user's spot_dance_sdk.py."""
    forward = min(.18, linear)
    turn = min(.35, angular)
    center = DancePose(.7)
    rest = DanceDrive(.35)
    wake_up = tuple(DancePose(.5, roll=.20 * sign) for sign in (1, -1, 1, -1, 1))
    crouch_and_pop = (DancePose(.6, height=-.08), DancePose(.5, height=.07)) * 3
    bow = tuple(DancePose(.8, pitch=.50 * sign, height=-.02) for sign in (1, -1, 1, -1, 1))
    turns = tuple(step for sign in (1, -1, 1, -1, -1, 1, -1, 1)
                  for step in (DanceDrive(1., turn=turn * sign), rest))
    walk = (DanceDrive(.6, forward=forward), rest, DanceDrive(.6, forward=-forward), rest) * 2
    reverse_walk = (DanceDrive(.6, forward=-forward), rest, DanceDrive(.6, forward=forward), rest) * 2
    sway = (DancePose(.7, yaw=.10), DancePose(.7, yaw=-.10), center)
    return (*wake_up, center, *crouch_and_pop, center, *bow, *turns,
            *walk, *sway, *reverse_walk, *sway, *bow, DancePose(2.2))
