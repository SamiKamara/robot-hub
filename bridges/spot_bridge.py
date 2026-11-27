"""Narrow Spot H1 bridge. JSONL stdin/stdout; no robot contact before explicit connect.

Native imports occur only in the explicitly launched bridge process, before its
stdin reader starts. Secrets enter through stdin only. SDK exception text and
protobufs are deliberately never printed. The H1 base remains separate from the P09 trainer/navigation subclass selected by this entry point.
"""
from __future__ import annotations

import contextlib
import importlib.metadata
import io
import json
import logging
import math
import queue
import re
import sys
import threading
import time
from dataclasses import dataclass
from wired_discovery import select, NetworkSelectionError

PROTOCOL = 1
SDK_VERSION = "5.2.0"
# Explicit project H1 qualification pairs, not a vendor compatibility guarantee.
# Keep literal reviewed releases: neither future 5.2.x nor arbitrary 5.x is allowed.
OPERATOR_ROBOT_VERSIONS = frozenset(("5.2.0", "5.2.1"))
RPC_TIMEOUT = 3.0
STARTUP_TIMEOUT = 20.0  # Unity's Spot first-state watchdog is 25 s, including process launch.
POWER_TIMEOUT = 30.0  # Application deadline, not a physical motion limit.
MAX_LINE = 32768
STARTUP_STAGES = frozenset(("validation", "runtime", "authentication", "directory", "time_sync",
                            "identity", "state", "estop_config", "estop_status", "measurement_validation"))
STARTUP_CODES = frozenset(("starting", "sdk_failure", "rpc_timeout", "startup_timeout",
                           "invalid_configuration", "invalid_measurement", "interrupted"))


class BridgeError(Exception):
    """A fixed, secret-free public reason."""


class ReleaseDeferred(BridgeError):
    """Pre-release readback failed before ReturnLease was called."""


class PollInterrupted(Exception):
    """A queued priority stop preempts additional read RPCs."""


class StartupError(BridgeError):
    """Only allowlisted stage/code diagnostics cross the process boundary."""

    def __init__(self, stage, code):
        self.stage = stage if stage in STARTUP_STAGES else "runtime"
        self.code = code if code in STARTUP_CODES else "sdk_failure"
        super().__init__("Spot read-only startup failed; inspect the startup stage and code.")


def number(value):
    return isinstance(value, (int, float)) and not isinstance(value, bool) and math.isfinite(value)


def seconds(stamp):
    return stamp.seconds + stamp.nanos / 1_000_000_000


@dataclass(frozen=True)
class Profile:
    expected_version: str
    expected_serial: str
    preset: str
    minimum: float
    maximum: float
    target: float
    rate: float
    maximum_delta: float
    timeout: float
    freshness: float
    tolerance: float
    estop_config_id: str
    estop_endpoint_id: str
    stop_velocity_tolerance: float
    stop_samples: int
    stand_preset: str = "stand"
    power_on_reviewed: bool = False
    emergency_mode: str = "endpoint"
    external_stop_description: str = ""
    stand_only: bool = False

    @classmethod
    def parse(cls, raw):
        if not raw or not raw.get("reviewed"):
            return None  # Connection/readback do not require physical test acceptance.
        if raw.get("reviewed") is not True or raw.get("stop_reviewed") is not True or raw.get("identity_reviewed") is not True:
            raise BridgeError("Reviewed physical test and stop procedure are required.")
        if raw.get("estop_verified") is not True or raw.get("stop_mode") != "safe_power_off":
            raise BridgeError("Review the independent E-stop and safe power-off stop procedure.")
        if raw.get("joint") != "body_pitch" or raw.get("units") != "rad":
            raise BridgeError("Only measured body_pitch in radians is supported by this H1 bridge.")
        if raw.get("sdk_version") != SDK_VERSION or raw.get("expected_version") not in OPERATOR_ROBOT_VERSIONS:
            raise BridgeError("Motion requires SDK 5.2.0 and a supported H1 operator robot release.")
        if type(raw.get("stand_only", False)) is not bool:
            raise BridgeError("Select an explicit stand-only or calibrated pitch test scope.")
        raw = dict(raw)
        stand_only = raw.get("stand_only", False)
        if stand_only:
            if raw.get("preset") != "stand":
                raise BridgeError("The stand-only profile allows only the standard SDK stand command.")
            # These are unused placeholders, not physical pitch limits/targets.
            # Standard stand delegates posture to the SDK, never to pose().
            raw.update(minimum=0.0, maximum=0.0, target=0.0, rate=0.0, maximum_delta=0.0, tolerance=0.0)
        numeric = ("minimum", "maximum", "target", "rate", "maximum_delta", "timeout", "freshness", "tolerance",
                   "stop_velocity_tolerance")
        if not all(number(raw.get(k)) for k in numeric):
            raise BridgeError("Finite reviewed bounds, rate, timing and tolerances are required.")
        lo, hi, target = raw["minimum"], raw["maximum"], raw["target"]
        if not stand_only and (not lo < hi or not lo <= target <= hi or not lo <= 0 <= hi):
            raise BridgeError("Pitch bounds must contain the target and neutral stand pitch.")
        positive = ("timeout", "freshness", "stop_velocity_tolerance") if stand_only else numeric[3:]
        if not all(raw[k] > 0 for k in positive):
            raise BridgeError("Reviewed rate, timing and tolerances must be positive.")
        if not stand_only and raw["tolerance"] >= hi - lo:
            raise BridgeError("Position tolerance must be narrower than the reviewed range.")
        if type(raw.get("stop_samples")) is not int or not 2 <= raw["stop_samples"] <= 100:
            raise BridgeError("Use two to one hundred distinct fresh stop samples.")
        emergency_mode = raw.get("emergency_mode", "endpoint")
        if emergency_mode not in ("endpoint", "external") or type(raw.get("power_on_reviewed", False)) is not bool:
            raise BridgeError("Select a reviewed independent emergency arrangement and explicit power-on review.")
        if emergency_mode == "external":
            description = raw.get("external_stop_description", "")
            if not isinstance(description, str) or not 5 <= len(description.strip()) <= 256:
                raise BridgeError("Describe the independently operated external power cutoff.")
            if not isinstance(raw.get("estop_config_id", ""), str):
                raise BridgeError("Record the observed E-stop configuration, including an empty configuration.")
        required_ids = ("preset", "expected_serial") + (("estop_config_id", "estop_endpoint_id") if emergency_mode == "endpoint" else ())
        for key in required_ids:
            if not isinstance(raw.get(key), str) or not raw[key].strip() or len(raw[key]) > 256:
                raise BridgeError("Reviewed preset and independent E-stop identifiers are required.")
        if (raw["preset"] == "stand" and not stand_only) or raw.get("stand_preset", "stand") != "stand":
            raise BridgeError("Reserve stand for the explicit supported stand test.")
        return cls(**{k: raw[k] for k in cls.__dataclass_fields__ if k in raw})


class SpotSDK:
    """Actual Boston Dynamics 5.2.0 calls, isolated for offline SDK doubles."""

    def __init__(self, clock=time.monotonic):
        self.robot = None
        self.lease = None
        self.keepalive = None
        self.lease_failed = threading.Event()
        self.lease_interrupted = threading.Event()
        self.stop_requested = threading.Event()
        self.acquire_state = "not_attempted"
        self.clock = clock
        self.startup_deadline = None
        self.startup_stage = "runtime"
        self.startup_progress = None
        self.network_guard=None

    def stage(self, stage):
        if self.startup_deadline is None:
            return
        self.startup_stage = stage
        self.check_stop_pending()
        self.request_timeout()
        if self.startup_progress is not None:
            self.startup_progress(stage)

    def request_timeout(self):
        if self.startup_deadline is None:
            return RPC_TIMEOUT
        remaining = self.startup_deadline - self.clock()
        if remaining <= 0:
            raise StartupError(self.startup_stage, "startup_timeout")
        return min(RPC_TIMEOUT, remaining)

    @staticmethod
    def failure_code(error):
        from bosdyn.client.exceptions import TimedOutError
        from bosdyn.client.time_sync import TimedOutError as SyncTimedOutError
        return "rpc_timeout" if isinstance(error, (TimedOutError, SyncTimedOutError, TimeoutError)) else "sdk_failure"

    def read_rpc(self, stage, function):
        self.stage(stage)
        self.check_stop_pending()
        try:
            result = function(timeout=self.request_timeout())
        except (PollInterrupted, StartupError):
            raise
        except Exception as error:
            if self.startup_deadline is None:
                raise
            self.request_timeout()
            raise StartupError(stage, self.failure_code(error)) from None
        self.check_stop_pending()
        self.request_timeout()  # A late RPC result cannot revive an expired startup.
        return result

    def connect(self, host, username, password):
        self.stage("runtime")
        for package in ("bosdyn-client", "bosdyn-api", "bosdyn-core"):
            if importlib.metadata.version(package) != SDK_VERSION:
                raise StartupError("runtime", "sdk_failure")
        import bosdyn.client
        from bosdyn.client.directory import DirectoryClient
        from bosdyn.client.estop import EstopClient
        from bosdyn.client.lease import LeaseClient
        from bosdyn.client.robot_command import RobotCommandClient
        from bosdyn.client.robot_id import RobotIdClient
        from bosdyn.client.robot_state import RobotStateClient
        from bosdyn.client.time_sync import TimeSyncClient
        from bosdyn.client.power import PowerClient
        sdk = bosdyn.client.create_standard_sdk("RobotHub-Spot-H1")
        self.robot = sdk.create_robot(host)
        self.read_rpc("authentication", lambda timeout: self.robot.authenticate(username, password, timeout=timeout))
        # ensure_client otherwise calls sync_with_directory with the SDK's 30 s
        # default timeout. Populate the directory explicitly with a bounded RPC.
        self.stage("directory")
        directory = self.robot.ensure_client(DirectoryClient.default_service_name)
        services = self.read_rpc("directory", directory.list)
        required = (RobotIdClient, RobotStateClient, EstopClient, LeaseClient, RobotCommandClient, TimeSyncClient, PowerClient)
        names = {service.name for service in services}
        if any(client.default_service_name not in names for client in required):
            raise StartupError("directory", "sdk_failure")
        self.robot.sync_with_services_list(services)
        self.id_client = self.robot.ensure_client(RobotIdClient.default_service_name)
        self.state_client = self.robot.ensure_client(RobotStateClient.default_service_name)
        self.estop_client = self.robot.ensure_client(EstopClient.default_service_name)
        self.lease_client = self.robot.ensure_client(LeaseClient.default_service_name)
        self.stage("time_sync")
        time_client = self.robot.ensure_client(TimeSyncClient.default_service_name)
        time_update = time_client.get_time_sync_update
        def bounded_time_update(*args, **kwargs):
            # TimeSyncEndpoint's background calls omit timeout in SDK 5.2.0;
            # bound those calls too, including cleanup's thread join.
            from bosdyn.client.exceptions import Error, TimedOutError
            try:
                kwargs["timeout"] = self.request_timeout()
                return time_update(*args, **kwargs)
            except StartupError:
                # SDK TimeSyncThread catches only its own Error subclasses.
                # Never let our deadline exception produce a stderr traceback.
                raise TimedOutError(None, "Spot startup deadline expired.") from None
            except Error:
                raise
            except Exception:
                raise Error("Spot time sync update failed.") from None
        time_client.get_time_sync_update = bounded_time_update
        time_sync = self.robot.time_sync
        sync_deadline = self.clock() + self.request_timeout()
        while not time_sync.has_established_time_sync:
            self.check_stop_pending()
            self.request_timeout()
            if time_sync.stopped:
                raise StartupError("time_sync", self.failure_code(time_sync.thread_exception))
            if self.clock() >= sync_deadline:
                raise StartupError("time_sync", "rpc_timeout")
            self.stop_requested.wait(max(0.0, min(0.1, sync_deadline - self.clock())))
        # RobotCommandClient.update_from accesses robot.time_sync and can start
        # its thread. Install the bounded time-sync call before creating it.
        self.check_stop_pending()
        self.request_timeout()
        self.command_client = self.robot.ensure_client(RobotCommandClient.default_service_name)
        self.power_client = self.robot.ensure_client(PowerClient.default_service_name)
        # No Lease.take/acquire, E-stop registration/config, power, motion or fault clearing.

    def read_snapshot(self):
        return (self.read_rpc("identity", self.id_client.get_id),
                self.read_rpc("state", self.state_client.get_robot_state),
                self.read_rpc("estop_config", self.estop_client.get_config),
                self.read_rpc("estop_status", self.estop_client.get_status))

    def sample(self):
        from bosdyn import geometry
        from bosdyn.api import estop_pb2, robot_state_pb2
        from bosdyn.client.frame_helpers import get_a_tform_b, ODOM_FRAME_NAME, BODY_FRAME_NAME
        ident, state, config, estop = self.read_snapshot()
        self.check_stop_pending()
        self.stage("measurement_validation")
        if (not state.HasField("kinematic_state") or
                not state.kinematic_state.HasField("acquisition_timestamp") or
                not state.kinematic_state.HasField("velocity_of_body_in_odom")):
            raise BridgeError("Fresh measured body timestamp and velocity are required.")
        pose = get_a_tform_b(state.kinematic_state.transforms_snapshot, ODOM_FRAME_NAME, BODY_FRAME_NAME)
        if pose is None:
            raise BridgeError("Measured body frame is unavailable.")
        velocity = state.kinematic_state.velocity_of_body_in_odom
        velocity_values = [getattr(v, axis) for v in (velocity.linear, velocity.angular)
                           for axis in ("x", "y", "z")]
        age = self.robot.time_sec() - seconds(state.kinematic_state.acquisition_timestamp)
        ver = ident.software_release.version
        endpoints = [{"id": ep.endpoint.unique_id, "name": ep.endpoint.name, "role": ep.endpoint.role,
                      "level_none": ep.stop_level == estop_pb2.ESTOP_LEVEL_NONE,
                      "age": seconds(ep.time_since_valid_response),
                      "timeout": seconds(ep.endpoint.timeout)} for ep in estop.endpoints]
        charges = [battery.charge_percentage.value for battery in state.battery_states
                   if battery.HasField('charge_percentage') and number(battery.charge_percentage.value)
                   and 0 <= battery.charge_percentage.value <= 100]
        return {"instance": ident.serial_number, "version": f"{ver.major_version}.{ver.minor_version}.{ver.patch_level}",
                "position": geometry.to_euler_zxy(pose.rot.to_proto()).pitch, "pose": pose,
                "upright": pose.rot.transform_point(0, 0, 1)[2] > 0,
                "age_seconds": age, "stamp": seconds(state.kinematic_state.acquisition_timestamp),
                "velocity": max(abs(v) for v in velocity_values),
                "feet_supported": len(state.foot_state)==4 and all(
                    foot.contact==robot_state_pb2.FootState.CONTACT_MADE for foot in state.foot_state),
                "powered": state.power_state.motor_power_state == robot_state_pb2.PowerState.STATE_ON,
                "power_off": state.power_state.motor_power_state == robot_state_pb2.PowerState.STATE_OFF,
                "faulted": bool(state.behavior_fault_state.faults or state.system_fault_state.faults),
                "battery_percent": min(charges) if charges else None,
                "low_battery_fault": any(fault.name == 'battery_fault' and fault.code == 21
                                         for fault in state.system_fault_state.faults),
                "battery_maintenance_only": bool(state.system_fault_state.faults) and not state.behavior_fault_state.faults
                    and all(fault.name == 'battery_fault' and fault.code == 29
                            and fault.severity == robot_state_pb2.SystemFault.SEVERITY_WARN
                            for fault in state.system_fault_state.faults),
                "time_sync": self.robot.time_sync.endpoint.has_established_time_sync,
                "estop_none": estop.stop_level == estop_pb2.ESTOP_LEVEL_NONE,
                "estop_config_id": config.unique_id, "estop_endpoints": endpoints}

    def check_stop_pending(self):
        if self.stop_requested.is_set():
            raise PollInterrupted()
        if self.network_guard:self.network_guard()

    @staticmethod
    def ethernet_probe(host,port,profile=None):
        # RobotId is public. No username/password, token, time sync, lease or power
        # is used while checking candidate peers on an active Ethernet segment.
        import bosdyn.client
        from bosdyn.client.robot_id import RobotIdClient
        for package in ('bosdyn-client','bosdyn-api','bosdyn-core'):
            if importlib.metadata.version(package)!=SDK_VERSION:return False
        robot=bosdyn.client.create_standard_sdk('RobotHub-Ethernet-Identity').create_robot(host)
        try:
            identity=robot.ensure_client(RobotIdClient.default_service_name).get_id(timeout=.75)
            return bool(identity.serial_number and (not profile or identity.serial_number==profile.expected_serial))
        finally:
            robot.__exit__(None,None,None);robot.shutdown()

    def acquire(self):
        from bosdyn.client.lease import LeaseKeepAlive
        from bosdyn.client.lease import ResourceAlreadyClaimedError
        # acquire refuses an existing owner's lease. There is intentionally no take path.
        self.check_stop_pending()
        self.acquire_state = "attempted"
        try:
            self.lease = self.lease_client.acquire(timeout=RPC_TIMEOUT)
        except ResourceAlreadyClaimedError:
            self.acquire_state = "refused"
            raise
        self.acquire_state = "owned"
        self.keepalive = LeaseKeepAlive(self.lease_client, must_acquire=True, return_at_exit=False,
                                       warnings=False, keep_running_cb=lambda: not self.lease_interrupted.is_set(),
                                       on_failure_callback=lambda _: self.lease_failed.set())

    def control_alive(self):
        return self.lease is not None and self.keepalive is not None and self.keepalive.is_alive() and not self.lease_failed.is_set()

    def interrupt_keepalive(self):
        # Explicit H1 test, admitted only before any actuation and with motors off.
        if self.keepalive is None:
            raise BridgeError("No owned lease keepalive is available for this test.")
        # Public SDK callback stops subsequent renewals; do not block the bridge
        # waiting on an in-flight retain RPC. The normal release joins the worker.
        self.lease_interrupted.set()
        self.lease_failed.set()

    def owns_control(self):
        return self.lease is not None

    def acquisition_refused(self):
        return self.acquire_state in ("not_attempted", "refused") and self.lease is None

    def stand(self):
        from bosdyn.client.robot_command import RobotCommandBuilder
        self.check_stop_pending()
        return self.command_client.robot_command(RobotCommandBuilder.synchro_stand_command(), timeout=RPC_TIMEOUT)

    def pose(self, sample, profile):
        from bosdyn.api import geometry_pb2, trajectory_pb2
        from bosdyn.api.spot import robot_command_pb2 as spot_command_pb2
        from bosdyn import geometry
        from bosdyn.client.robot_command import RobotCommandBuilder
        from bosdyn.util import seconds_to_duration
        self.check_stop_pending()
        measured = sample["pose"]
        angles = geometry.to_euler_zxy(measured.rot.to_proto())
        roll, pitch, yaw = angles.roll, angles.pitch, angles.yaw
        duration = abs(profile.target - pitch) / profile.rate
        if abs(profile.target - pitch) <= profile.tolerance:
            raise BridgeError("Pitch is already within the reviewed target tolerance; no trajectory is sent.")
        if duration <= 0 or duration >= profile.timeout:
            raise BridgeError("Reviewed pitch/rate cannot complete inside the command timeout.")
        rotation = geometry.EulerZXY(yaw=yaw, roll=roll, pitch=profile.target).to_quaternion()
        end = geometry_pb2.SE3Pose(position=geometry_pb2.Vec3(x=measured.x, y=measured.y, z=measured.z),
                                  rotation=rotation)
        points = [trajectory_pb2.SE3TrajectoryPoint(pose=measured.to_proto()),
                  trajectory_pb2.SE3TrajectoryPoint(pose=end, time_since_reference=seconds_to_duration(duration))]
        trajectory = trajectory_pb2.SE3Trajectory(points=points,
            pos_interpolation=trajectory_pb2.POS_INTERP_LINEAR, ang_interpolation=trajectory_pb2.ANG_INTERP_LINEAR)
        params = spot_command_pb2.MobilityParams(body_control=spot_command_pb2.BodyControlParams(
            body_pose=spot_command_pb2.BodyControlParams.BodyPose(root_frame_name="odom", base_offset_rt_root=trajectory)))
        return self.command_client.robot_command(RobotCommandBuilder.synchro_stand_command(params=params),
                                                timeout=RPC_TIMEOUT)

    def power_on(self):
        from bosdyn.api import power_pb2
        self.check_stop_pending()
        response = self.power_client.power_command(power_pb2.PowerCommandRequest.REQUEST_ON_MOTORS, timeout=RPC_TIMEOUT)
        if response.status not in (power_pb2.STATUS_IN_PROGRESS, power_pb2.STATUS_SUCCESS):
            raise BridgeError("Robot did not accept motor startup; review robot readiness.")
        return response.power_command_id

    def power_feedback(self, command_id):
        from bosdyn.api import power_pb2
        self.check_stop_pending()
        status = self.power_client.power_command_feedback(command_id, timeout=RPC_TIMEOUT)
        return {"complete": status == power_pb2.STATUS_SUCCESS,
                "failed": status not in (power_pb2.STATUS_IN_PROGRESS, power_pb2.STATUS_SUCCESS)}

    def safe_stop(self):
        from bosdyn.client.robot_command import RobotCommandBuilder
        # This is a reviewed safing operation: safe position, then motor power off.
        # Freeze has no balancing control and is never used here.
        if self.network_guard:self.network_guard()
        return self.command_client.robot_command(RobotCommandBuilder.safe_power_off_command(), timeout=RPC_TIMEOUT)

    def feedback(self, command_id, stopping=False, *, timeout=RPC_TIMEOUT):
        from bosdyn.api import basic_command_pb2
        self.check_stop_pending()
        response = self.command_client.robot_command_feedback(command_id, timeout=timeout)
        if stopping:
            full = response.feedback.full_body_feedback
            status = full.status
            complete = full.safe_power_off_feedback.status == basic_command_pb2.SafePowerOffCommand.Feedback.STATUS_POWERED_OFF
        else:
            mobility = response.feedback.synchronized_feedback.mobility_command_feedback
            status = mobility.status
            complete = mobility.stand_feedback.status == basic_command_pb2.StandCommand.Feedback.STATUS_IS_STANDING
        age = self.feedback_age(response.header.response_timestamp)
        processing = status == basic_command_pb2.RobotCommandFeedbackStatus.STATUS_PROCESSING
        return {"complete": complete and processing, "failed": not processing, "age_seconds": age,
                "code": basic_command_pb2.RobotCommandFeedbackStatus.Status.Name(status)}

    def feedback_age(self, stamp):
        # Time sync estimates can put a fresh reply a few milliseconds ahead.
        # Wait for the SAME reply to age, accounting for actual monotonic time;
        # never clamp ages or admit larger future offsets/stale feedback.
        age=self.robot.time_sec()-seconds(stamp)
        if -.010<=age<0:
            started=self.clock()
            self.stop_requested.wait(-age+.001)
            self.check_stop_pending()
            age+=self.clock()-started
        return age

    def release(self):
        # Confirm ReturnLease RPC before stopping keepalive or disposing the session.
        if self.network_guard:self.network_guard()
        self.lease_client.return_lease(self.robot.lease_wallet.get_lease(), timeout=RPC_TIMEOUT)
        self.lease = None
        if self.keepalive is not None:
            self.keepalive.shutdown()
            self.keepalive = None

    def close(self):
        if self.lease is not None:
            raise BridgeError("Control ownership must be resolved before SDK cleanup.")
        if self.robot is not None:
            # Public context-manager lifecycle stops authentication/time-sync threads;
            # shutdown alone closes channels without stopping those threads in 5.2.0.
            self.robot.__exit__(None, None, None)
            self.robot.shutdown()
            self.robot = None

    def abandon_parent(self):
        # Parent disappearance is not verified stop. Do not auto-return ownership;
        # stop renewals so documented robot lease-loss behavior and independent E-stop act.
        if self.keepalive is not None:
            self.keepalive.shutdown()
            self.keepalive = None


class SpotBridge:
    application_id = "exercise-trainer"
    estop_age_limited_by_telemetry = True
    def __init__(self, sdk_factory=SpotSDK, clock=time.monotonic):
        self.sdk_factory = sdk_factory
        self.clock = clock
        self.sdk = None
        self.generation = ""
        self.instance = ""
        self.profile = None
        self.profile_reason = "Physical test profile is unreviewed; read-only connection."
        self.sequence = 0
        self.sample = None
        self.owned = False
        self.stopped = False
        self.stop_verified = False
        self.faulted = False
        self.active = None
        self.stop_action = None
        self.power_action = None  # Retained through STOP until late power delivery is resolved.
        self.seen_requests = set()
        self.last_stop_stamp = None
        self.stop_count = 0
        self.incoming_stop = threading.Event()
        self.acquire_refused = False
        self.was_motion_ready = False
        self.actuation_attempted = False
        self.standing_verified = False
        self.pitch_attempted = False  # One H1 pitch delivery attempt per bridge session; never rearm on feedback/stand.
        self.startup_stage = "validation"
        self.startup_progress = None
        self.pending_stop_generations = set()
        self.stop_lock = threading.Lock()
        self.network_selection=None
        self.network_events=[]

    def network_notice(self,result,endpoint=''):
        self.network_events.append(self.event('network',result=result,network_endpoint=endpoint))
        if self.startup_progress is not None:self.startup_progress(self.network_events[-1])

    def event(self, kind, **fields):
        return dict(protocol=PROTOCOL, generation=self.generation, kind=kind, **fields)

    def result(self, request, result, message):
        return self.event("result", request=request, result=result, message=message)

    def startup_event(self, stage, code, result="Failed"):
        # Do not reflect input, SDK exception strings, or arbitrary callback data.
        stage = stage if stage in STARTUP_STAGES else "runtime"
        code = code if code in STARTUP_CODES else "sdk_failure"
        return self.event("startup", stage=stage, code=code, result=result,
                          message="Spot read-only startup is in progress." if result == "Running" else
                                  "Spot read-only startup failed; inspect the startup stage and code.")

    def report_startup(self, stage):
        self.startup_stage = stage if stage in STARTUP_STAGES else "runtime"
        if self.startup_progress is not None:
            self.startup_progress(self.startup_event(self.startup_stage, "starting", "Running"))

    def notice_stop(self, msg):
        generation = msg.get("generation")
        if not isinstance(generation, str) or not re.fullmatch(r"[a-fA-F0-9]{32}", generation):
            return
        with self.stop_lock:
            # The reader can run before connect binds its generation. Remember
            # queued STOPs without admitting a stale generation to this session.
            if len(self.pending_stop_generations) < 8:
                self.pending_stop_generations.add(generation)
            if generation == self.generation:
                self.incoming_stop.set()

    def bind_generation(self, generation):
        with self.stop_lock:
            self.generation = generation
            if generation in self.pending_stop_generations:
                self.incoming_stop.set()

    def handle(self, msg):
        request = ""
        op = None
        try:
            if not isinstance(msg, dict) or type(msg.get("protocol")) is not int or msg["protocol"] != PROTOCOL:
                raise BridgeError("Invalid bridge protocol.")
            # Unity's shared DTO emits unused nullable/empty fields. Ignore only
            # those known empty fields; supplied arbitrary motion data is rejected.
            known = {"protocol", "op", "generation", "request", "preset", "robot", "application",
                     "instance", "host", "username", "password", "profile", "trainer_json", "network"}
            msg = {k: v for k, v in msg.items() if k not in known or v not in (None, "")}
            request = msg.get("request", "")
            if not isinstance(request, str) or len(request) > 256:
                raise BridgeError("Invalid request identifier.")
            op = msg.get("op")
            if op == "connect" and not self.generation:
                generation = msg.get("generation", "")
                if (isinstance(generation, str) and re.fullmatch(r"[a-fA-F0-9]{32}", generation)
                        and msg.get("robot") == "spot" and msg.get("application") == self.application_id):
                    # Even failed read-only startup has a matching, cleanable generation.
                    self.bind_generation(generation)
                    self.instance = msg.get("instance", "")
            allowed = {"connect": {"protocol", "op", "generation", "robot", "application", "instance", "host", "username", "password", "profile", "trainer_json", "network"},
                       "poll": {"protocol", "op", "generation"},
                       "acquire": {"protocol", "op", "generation", "request"},
                       "power_on": {"protocol", "op", "generation", "request"},
                       "test_lease_loss": {"protocol", "op", "generation", "request"},
                       "move": {"protocol", "op", "generation", "request", "preset"},
                       "stop": {"protocol", "op", "generation", "request"},
                       "release": {"protocol", "op", "generation", "request"},
                       "disconnect": {"protocol", "op", "generation", "request"}}
            if op not in allowed or set(msg) - allowed[op]:
                raise BridgeError("Unsupported operation or unexpected bridge fields.")
            if op == "connect":
                return self.connect(msg)
            if msg.get("generation") != self.generation or not self.generation:
                raise BridgeError("Stale or missing session generation.")
            if op == "poll":
                return self.poll()
            if op == "acquire":
                return self.acquire(request)
            if op == "power_on":
                return self.power_on(request)
            if op == "test_lease_loss":
                return self.test_lease_loss(request)
            if op == "move":
                return self.move(request, msg.get("preset"))
            if op == "stop":
                with self.stop_lock:
                    self.incoming_stop.clear()
                    self.pending_stop_generations.discard(self.generation)
                return self.stop(request)
            if op in ("release", "disconnect"):
                return self.release(request)
            raise BridgeError("Unsupported bridge operation.")
        except NetworkSelectionError as error:
            self.faulted=True
            return self.network_events+[self.event('error',request=request,result='Failed',message=str(error))]
        except StartupError as error:
            return [self.startup_event(error.stage, error.code)]
        except ReleaseDeferred as error:
            event=self.result(request, 'Rejected', str(error))
            event['code']='release_deferred'
            return [event]
        except BridgeError as error:
            if op == "connect" and self.generation:
                code = "invalid_measurement" if self.startup_stage == "measurement_validation" else "invalid_configuration"
                return [self.startup_event(self.startup_stage, code)]
            return [self.result(request, "Rejected", str(error))]
        except PollInterrupted:
            if op == "connect" and self.generation:
                return [self.startup_event(self.startup_stage, "interrupted")]
            return []  # Reader already queued matching STOP; no extra read RPC starts.
        except Exception:
            # SDK exceptions can contain credentials or arbitrary response details.
            self.faulted = True
            self.active = None
            if op == "connect" and self.generation:
                return [self.startup_event(self.startup_stage, "sdk_failure")]
            return [self.event("error", request=request, result="Failed",
                               message="Spot SDK request failed; control and stop state remain unverified.")]

    def connect(self, msg):
        self.report_startup("validation")
        deadline = self.clock() + STARTUP_TIMEOUT
        if self.sdk is not None:
            raise BridgeError("Release the previous session before connecting.")
        generation, instance, host = (msg.get(k) for k in ("generation", "instance", "host"))
        if msg.get("robot") != "spot" or msg.get("application") != self.application_id:
            raise BridgeError("Spot application context is required.")
        if not isinstance(generation, str) or not re.fullmatch(r"[a-fA-F0-9]{32}", generation):
            raise BridgeError("A GUID session generation is required.")
        if not all(isinstance(v, str) and v.strip() and len(v) <= 256 for v in (instance, host)):
            raise BridgeError("Session generation, actual serial and endpoint are required.")
        if not re.fullmatch(r"[A-Za-z0-9.-]+", host):
            raise BridgeError("Use the configured Spot SDK host without a URL or command arguments.")
        if not all(isinstance(msg.get(k), str) and msg[k] and len(msg[k]) <= 2048 for k in ("username", "password")):
            raise BridgeError("Robot credentials must be supplied through the protected app connection flow.")
        self.bind_generation(generation)
        self.instance = instance
        try:
            self.profile = Profile.parse(msg.get("profile"))
        except (BridgeError, TypeError, AttributeError) as error:
            self.profile = None
            self.profile_reason = str(error) if isinstance(error, BridgeError) else "Physical test profile is invalid; read-only connection."
        self.report_startup("runtime")
        if self.incoming_stop.is_set():
            raise PollInterrupted()
        sdk = self.sdk_factory()
        sdk.stop_requested = self.incoming_stop
        sdk.clock = self.clock
        sdk.startup_deadline = deadline
        sdk.startup_progress = self.report_startup
        self.sdk = sdk  # A priority stop can close an interrupted read-only startup.
        try:
            self.network_selection=select('spot',host,msg.get('network'),lambda h,p:sdk.ethernet_probe(h,p,self.profile),
                stop=self.incoming_stop,notify=self.network_notice if (msg.get('network') or {}).get('ethernet_first') is not None else None)
            self.network_selection.ensure()
            sdk.network_guard=self.network_selection.ensure if self.network_selection.source else None
            sdk.connect(self.network_selection.endpoint, msg["username"], msg["password"])
            if self.incoming_stop.is_set():
                raise PollInterrupted()
            if self.clock() >= deadline:
                raise StartupError(self.startup_stage, "startup_timeout")
            for attempt in range(3):
                sample = self.read_sample()
                self.report_startup("measurement_validation")
                if self.incoming_stop.is_set():
                    raise PollInterrupted()
                if self.clock() >= deadline:
                    raise StartupError("measurement_validation", "startup_timeout")
                age = self.sample_age(sample)
                if (not sample["time_sync"] or not isinstance(sample["instance"], str) or not sample["instance"] or
                        not isinstance(sample["version"], str) or not sample["version"] or
                        not all(number(sample[key]) for key in ("stamp", "position", "velocity")) or
                        not number(age) or age < 0):
                    raise StartupError("measurement_validation", "invalid_measurement")
                if self.fresh(sample):
                    break
                if attempt == 2:
                    raise StartupError("measurement_validation", "invalid_measurement")
            self.sample = sample
            event = self.state_event(sample)
            sdk.startup_deadline = None
            sdk.startup_progress = None
            return ([] if self.startup_progress is not None else self.network_events)+[event]
        except Exception:
            # Partial authentication/time-sync failures have never acquired control.
            try:
                sdk.close()
            except Exception:
                pass  # Retain the SDK so release retries cleanup instead of inventing acknowledgement.
            else:
                self.sdk = None
            raise
        finally:
            msg.pop("password", None)
            msg.pop("username", None)

    def estop_ready(self, sample):
        profile = self.profile
        if not profile or sample["estop_config_id"] != profile.estop_config_id or not sample["estop_none"]:
            return False
        if profile.emergency_mode == "external":
            # SDK >=3.3 permits an empty E-stop configuration. Never disable or
            # replace existing endpoints; external cutoff review is independent.
            return not sample["estop_endpoints"]
        endpoint = next((e for e in sample["estop_endpoints"] if e["id"] == profile.estop_endpoint_id), None)
        if (endpoint is None or not endpoint["level_none"] or not number(endpoint["age"])
                or not number(endpoint["timeout"]) or endpoint["timeout"] <= 0):
            return False
        deadline = endpoint["timeout"]
        if self.estop_age_limited_by_telemetry:
            deadline = min(deadline, profile.freshness)
        return 0 <= endpoint["age"] < deadline

    def fresh(self, sample):
        freshness = self.profile.freshness if self.profile else RPC_TIMEOUT
        return (number(self.sample_age(sample)) and 0 <= self.sample_age(sample) <= freshness
                and number(sample["stamp"]) and number(sample["position"]) and number(sample["velocity"]))

    def read_sample(self):
        if self.network_selection:self.network_selection.ensure()
        sample = self.sdk.sample()
        sample["received_at"] = self.clock()
        return sample

    def sample_age(self, sample):
        age = sample["age_seconds"]
        if not number(age):
            return float("nan")
        elapsed = self.clock() - sample.get("received_at", self.clock())
        return age + elapsed if number(elapsed) and elapsed >= 0 else float("nan")

    def matching_motion_state(self, sample):
        return bool(self.profile and sample["instance"] == self.profile.expected_serial
                    and sample["version"] == self.profile.expected_version and sample["time_sync"]
                    and sample.get("upright") is True
                    and number(sample["position"]) and (self.profile.stand_only or
                        self.profile.minimum <= sample["position"] <= self.profile.maximum))

    def capability(self, sample):
        return self.matching_motion_state(sample) and self.fresh(sample)

    def can_acquire(self, sample):
        return bool(self.sdk is not None and not self.stopped and not self.faulted and not self.owned
                    and not self.incoming_stop.is_set() and self.capability(sample)
                    and self.estop_ready(sample) and not sample["faulted"])

    def control_conditions(self, sample, powered=True):
        return bool(self.matching_motion_state(sample) and self.estop_ready(sample) and not sample["faulted"]
                    and (not powered or sample["powered"]) and self.owned and self.sdk.control_alive()
                    and not self.stopped and not self.faulted)

    def ready(self, sample, powered=True):
        return self.fresh(sample) and self.control_conditions(sample, powered)

    def state_event(self, sample):
        self.sequence += 1
        # Invalid scalars never enter JSON or the Unity clock mapping.
        measured_age = self.sample_age(sample)
        age = measured_age if number(measured_age) and measured_age >= 0 else RPC_TIMEOUT + 1
        position = sample["position"] if number(sample["position"]) else 0.0
        endpoints = ",".join(e["id"] for e in sample["estop_endpoints"])
        powering = self.active is not None and self.active["preset"] == "power_on"
        if self.ready(sample) and not powering:
            self.was_motion_ready = True
        return self.event("state", sequence=self.sequence, instance=self.instance, version=sample["version"],
            position=position, age_seconds=age, capability=self.capability(sample), control_ready=self.ready(sample) and not powering,
            power_on_allowed=self.can_power_on(sample),
            acquire_allowed=self.can_acquire(sample),
            pitch_allowed=bool(not self.profile.stand_only and not self.pitch_attempted and self.active is None
                and self.standing_verified and self.ready(sample)
                and abs(self.profile.target - sample["position"]) > self.profile.tolerance) if self.profile else False,
            fault_test_allowed=self.can_test_lease_loss(sample),
            motors_on=sample["powered"], motors_off=sample["power_off"],
            velocity=sample["velocity"] if number(sample["velocity"]) else 0.0,
            sample_stamp=sample["stamp"] if number(sample["stamp"]) else 0.0,
            control_owned=bool(self.owned and self.sdk is not None and self.sdk.control_alive()),
            summary=f"Actual serial {sample['instance']}; robot software {sample['version']}; SDK {SDK_VERSION}; measured body pitch {position:.5f} rad; motors {'on' if sample['powered'] else 'off' if sample['power_off'] else 'unknown'}; "
                    f"time sync {'ready' if sample['time_sync'] else 'unavailable'}; "
                    f"E-stop {'clear' if sample['estop_none'] else 'blocking'}; "
                    f"faults {'present' if sample['faulted'] else 'none'}; "
                    f"max measured velocity component {sample['velocity']:.6f}; "
                    f"E-stop config {sample['estop_config_id']}; endpoint IDs {endpoints}; "
                    f"{'control held' if self.owned else 'read-only'}; trainer actions disabled" +
                    ("; scope: standard stand only, custom pitch disabled" if self.profile and self.profile.stand_only else "") +
                    ("; inverted/sideways body orientation: place Spot in a supported upright starting pose"
                     if sample.get("upright") is not True else "") +
                    ("; robot/SDK pair is outside the H1 operator qualification allowlist; motion disabled"
                     if sample["version"] not in OPERATOR_ROBOT_VERSIONS else "") +
                    (f"; {self.profile_reason}" if not self.profile else ""))

    def require_sdk(self):
        if self.sdk is None:
            raise BridgeError("Explicit Spot connection is required.")

    def can_power_on(self, sample):
        return bool(self.profile and self.profile.power_on_reviewed and self.ready(sample, powered=False)
                    and sample["power_off"] and not sample["powered"] and self.active is None
                    and self.power_action is None and not self.incoming_stop.is_set())

    def power_on(self, request):
        self.require_sdk()
        if not request or request in self.seen_requests:
            raise BridgeError("Motor startup requires a new request; power commands are never replayed.")
        sample = self.read_sample()
        if not self.can_power_on(sample):
            raise BridgeError("Motor startup requires explicit review, supported pose, motors off, healthy control and independent shutdown readiness.")
        self.actuation_attempted = True
        self.seen_requests.add(request)
        action = {"request": request, "id": None, "started": self.clock(), "preset": "power_on",
                  "sample_stamp": sample["stamp"], "terminal": False, "terminal_stamp": sample["stamp"]}
        self.active = self.power_action = action
        action["id"] = self.sdk.power_on()  # Ambiguous delivery retains the action and control responsibility.
        return [self.result(request, "Accepted", "Motor startup accepted; await SDK feedback and fresh motor-on state. Stand is a separate action.")]

    def acquire(self, request):
        self.require_sdk()
        if self.stopped or self.faulted or self.owned:
            raise BridgeError("A stopped, failed or owning session cannot acquire new control.")
        sample = self.prepare_acquisition(self.read_sample())
        if not self.can_acquire(sample):
            raise BridgeError("Fresh matching identity, reviewed profile and independent E-stop readiness are required.")
        # Mark possible ownership before the compound acquire/keepalive call. If a
        # later step fails, cleanup cannot silently drop a successfully acquired lease.
        self.owned = True
        try:
            self.sdk.acquire()
        except Exception:
            self.acquire_refused = self.sdk.acquisition_refused()
            self.owned = not self.acquire_refused  # Unknown delivery retains possible ownership.
            raise
        if not self.sdk.control_alive():
            self.faulted = True
            raise BridgeError("Lease keepalive is not healthy; control state is unverified.")
        self.sample = self.read_sample()
        return [self.result(request, "Accepted", "Body lease acquired without takeover; no power or motion command sent."),
                self.state_event(self.sample)]

    def prepare_acquisition(self, sample):
        return sample

    def can_test_lease_loss(self, sample):
        return bool(not self.actuation_attempted and self.active is None and self.ready(sample, powered=False)
                    and sample["power_off"] and not sample["powered"]
                    and sample["velocity"] <= self.profile.stop_velocity_tolerance)

    def test_lease_loss(self, request):
        self.require_sdk()
        sample = self.read_sample()
        if not request or request in self.seen_requests or not self.can_test_lease_loss(sample):
            raise BridgeError("Lease interruption requires a fresh session, owned healthy lease, settled motors off and no prior actuation.")
        self.seen_requests.add(request)
        self.faulted = True  # Invalidate admission before interrupting renewals.
        self.standing_verified = False
        self.sdk.interrupt_keepalive()
        return [self.state_event(sample), self.event("error", request=request, result="Failed",
                message="Requested H1 lease check-in interruption; motion is locked and verified cleanup is required.")]

    def passive_safe_sample(self, sample):
        return bool(not self.actuation_attempted and self.power_action is None and self.active is None
                    and self.profile and sample["instance"] == self.profile.expected_serial
                    and sample["version"] == self.profile.expected_version and sample["time_sync"]
                    and self.fresh(sample) and sample["power_off"] and not sample["powered"]
                    and sample["velocity"] <= self.profile.stop_velocity_tolerance)

    def move(self, request, preset):
        self.require_sdk()
        if not request or request in self.seen_requests:
            raise BridgeError("Motion requires a new nonempty request identifier; movement is never replayed.")
        if self.profile and preset == self.profile.preset and not self.profile.stand_only and self.pitch_attempted:
            raise BridgeError("One pitch attempt per H1 session. STOP, verify release and reconnect before another trial.")
        if self.active is not None:
            raise BridgeError("Only one operator movement may be in flight.")
        sample = self.read_sample()
        if not self.ready(sample):
            raise BridgeError("Fresh physical profile, power, lease and independent E-stop readiness are required.")
        if preset not in (self.profile.stand_preset, self.profile.preset):
            raise BridgeError("Only the reviewed stand or body-pitch preset is allowed.")
        if preset != self.profile.stand_preset and not self.standing_verified:
            raise BridgeError("Complete the explicit standard stand test before custom pitch motion.")
        if preset != self.profile.stand_preset and abs(self.profile.target - sample["position"]) <= self.profile.tolerance:
            raise BridgeError("Pitch is already within the reviewed target tolerance; no trajectory is sent.")
        target = 0.0 if preset == self.profile.stand_preset else self.profile.target
        if not self.profile.stand_only and abs(target - sample["position"]) > self.profile.maximum_delta:
            raise BridgeError("The selected movement exceeds the reviewed single-test displacement.")
        if not self.profile.stand_only and preset == self.profile.preset and abs(self.profile.target - sample["position"]) / self.profile.rate >= self.profile.timeout:
            raise BridgeError("Reviewed pitch/rate cannot complete inside the command timeout.")
        self.actuation_attempted = True
        if preset != self.profile.stand_preset:
            self.pitch_attempted = True  # Consume before SDK delivery, including ambiguous failure; no timer-based retry.
        if preset == self.profile.stand_preset:
            self.standing_verified = False
        self.seen_requests.add(request)  # Before RPC: ambiguous dispatch is never replayed.
        self.active = {"request": request, "id": None, "started": self.clock(), "preset": preset,
                       "sample_stamp": sample["stamp"], "completion_count": 0, "completion_stamp": sample["stamp"]}
        self.active["id"] = self.sdk.stand() if preset == self.profile.stand_preset else self.sdk.pose(sample, self.profile)
        return [self.result(request, "Accepted", "Spot command accepted; physical completion is pending.")]

    def poll(self):
        self.require_sdk()
        return self.poll_sample(self.read_sample())

    def poll_sample(self, sample):
        self.sample = sample
        events = []
        if self.stop_action is not None and not self.stop_verified:
            events.extend(self.poll_stop(sample))
        elif self.stop_verified and self.stop_action is not None:
            valid = self.passive_safe_sample(sample) if self.stop_action.get("passive") else self.safe_sample(
                sample, self.sdk.feedback(self.stop_action["id"], stopping=True))
            if not valid:
                self.stop_verified = False
                self.stop_count = 0
                events.append(self.result(self.stop_action["request"], "Failed", "Previously verified safing state changed; cleanup remains blocked."))
        elif self.active is not None:
            action = self.active
            if action["preset"] == "power_on":
                events.extend(self.poll_power(sample))
            elif not self.ready(sample) or self.clock() - action["started"] >= self.profile.timeout:
                self.active = None
                self.faulted = True
                events.append(self.result(action["request"], "Failed", "Movement readiness was lost or command timed out; stop remains required."))
            else:
                feedback = self.sdk.feedback(action["id"])
                if self.defer_motion_feedback(sample, feedback, action):
                    events.append(self.result(action['request'], 'Running', 'Waiting for fresh stand feedback; motors remain on.'))
                elif not self.fresh(sample) or not self.feedback_fresh(feedback) or feedback["failed"]:
                    self.active = None
                    self.faulted = True
                    result = self.result(action["request"], "Failed", "Fresh SDK command feedback did not confirm progress; stop remains required.")
                    result['code'] = feedback.get('code', '') if feedback['failed'] else 'FEEDBACK_AGE_INVALID'
                    events.append(result)
                elif self.motion_complete(sample, feedback, action):
                    self.active = None
                    if action["preset"] == self.profile.stand_preset:
                        self.standing_verified = True
                    events.append(self.result(action["request"], "Completed", "Fresh SDK stand feedback and measured body pose confirm completion."))
                else:
                    events.append(self.result(action["request"], "Running", "Awaiting SDK stand feedback and measured body pose."))
        elif self.owned and not self.stopped and (not self.sdk.control_alive() or not self.capability(sample)
                or not self.estop_ready(sample) or sample["faulted"] or
                (self.was_motion_ready and not sample["powered"])):
            self.faulted = True
            events.append(self.event("error", result="Failed", message="Physical readiness or lease keepalive was lost; motion stays disabled and stop is unverified."))
        return [self.state_event(sample)] + events

    def defer_motion_feedback(self, sample, feedback, action):
        return False

    def motion_complete(self, sample, feedback, action):
        if not self.profile.stand_only:
            return feedback["complete"] and sample["stamp"] > action["sample_stamp"] and abs(sample["position"] -
                (0.0 if action["preset"] == self.profile.stand_preset else self.profile.target)) <= self.profile.tolerance
        # SDK stand feedback plus distinct fresh, supported, settled measurements.
        # No invented pitch target, trajectory, rate or joint range is applied.
        if sample["stamp"] <= action["completion_stamp"]:
            action["completion_count"] = 0
            return False
        action["completion_stamp"] = sample["stamp"]
        action["completion_count"] = action["completion_count"] + 1 if (
            feedback["complete"] and sample["velocity"] <= self.profile.stop_velocity_tolerance) else 0
        return action["completion_count"] >= self.profile.stop_samples

    def feedback_fresh(self, feedback):
        return number(feedback["age_seconds"]) and 0 <= feedback["age_seconds"] <= self.profile.freshness

    def poll_power(self, sample):
        action = self.power_action
        feedback = self.sdk.power_feedback(action["id"])
        if feedback["complete"] or feedback["failed"]:
            action["terminal"] = True
            action["terminal_stamp"] = sample["stamp"]
        if (not self.ready(sample, powered=False) or feedback["failed"] or
                self.clock() - action["started"] >= POWER_TIMEOUT):
            self.active = None
            self.faulted = True
            return [self.result(action["request"], "Failed", "Motor startup failed or timed out; STOP and verified cleanup are required.")]
        if feedback["complete"] and sample["powered"] and sample["stamp"] > action["sample_stamp"] and self.fresh(sample):
            self.active = None
            return [self.result(action["request"], "Completed", "SDK success and fresh measured motor-on state confirm startup. Stand has not been requested.")]
        return [self.result(action["request"], "Running", "Waiting for motor startup feedback and fresh measured motor-on state.")]

    def stop(self, request):
        if not request:
            raise BridgeError("Stop requires a nonempty request identifier.")
        self.stopped = True
        self.standing_verified = False
        self.active = None  # Priority invalidation before any SDK operation.
        if not self.owned:
            if self.acquire_refused:
                return [self.result(request, "ControlNotAcquired", "Spot conclusively refused the body lease; this bridge sent no motion or takeover.")]
            return [self.result(request, "ReadOnlyClosed", "Read-only session closed; this bridge acquired no control or motion.")]
        self.require_sdk()
        if not self.profile:
            raise BridgeError("A reviewed safe power-off procedure is required; retain independent emergency controls.")
        if self.stop_verified:
            events = self.poll()
            if self.stop_verified:
                events.append(self.result(request, "StopVerified", "Fresh feedback/state rechecks preserve verified safing; no movement was replayed."))
            return events
        if self.stop_action is not None:
            if self.stop_action["request"] != request:
                raise BridgeError("Retry the existing stop request; no competing safing command is sent.")
            if self.stop_action["id"] is None and not self.stop_action.get("passive"):
                raise BridgeError("Stop delivery is ambiguous; use independent emergency controls and resolve ownership.")
            return self.poll()
        # With no power/movement delivery ever possible, verify the already-off
        # robot from real advancing measurements. Do not send a physical command
        # solely to exercise a motors-off communication-failure trial.
        self.stop_action = {"request": request, "id": None, "started": self.clock(),
                            "passive": not self.actuation_attempted and self.sample is not None
                            and self.sample["power_off"] and not self.sample["powered"]}
        self.last_stop_stamp = self.sample["stamp"] if self.sample else None
        if self.stop_action["passive"]:
            return [self.result(request, "Running", "No actuation was sent; awaiting distinct fresh motor-off measurements before release.")]
        self.stop_action["id"] = self.sdk.safe_stop()
        return [self.result(request, "Accepted", "Safe power-off accepted; await fresh powered-off feedback and state.")]

    def poll_stop(self, sample):
        action = self.stop_action
        if action.get("passive"):
            valid = self.passive_safe_sample(sample)
            if self.last_stop_stamp is None or sample["stamp"] > self.last_stop_stamp:
                self.stop_count = self.stop_count + 1 if valid else 0
                self.last_stop_stamp = sample["stamp"]
            else:
                self.stop_count = 0
            if self.stop_count >= self.profile.stop_samples:
                self.stop_verified = True
                return [self.result(action["request"], "StopVerified", "No actuation was sent; distinct fresh motor-off and settled measurements verify passive safing.")]
            if self.clock()-action["started"] >= self.profile.timeout:
                return [self.result(action["request"], "Failed", "Passive safing timed out; ownership remains retained until fresh motor-off evidence.")]
            return [self.result(action["request"], "Running", "Passive safing awaits fresh matching motor-off state; ownership is retained.")]
        if action["id"] is None:
            return []
        power = self.power_action
        if power is not None and not power["terminal"] and power["id"] is not None:
            status = self.sdk.power_feedback(power["id"])
            if status["complete"] or status["failed"]:
                power["terminal"] = True
                power["terminal_stamp"] = sample["stamp"]
        feedback = self.sdk.feedback(action["id"], stopping=True)
        valid = self.safe_sample(sample, feedback)
        if self.last_stop_stamp is None or sample["stamp"] > self.last_stop_stamp:
            self.stop_count = self.stop_count + 1 if valid else 0
            self.last_stop_stamp = sample["stamp"]
        else:
            self.stop_count = 0  # Repeated/out-of-order readback is not new physical evidence.
        if self.stop_count >= self.profile.stop_samples:
            self.stop_verified = True
            return [self.result(action["request"], "StopVerified", "Fresh SDK safe-power-off feedback, distinct motor-off samples and measured low velocity confirm safing.")]
        if self.clock() - action["started"] >= self.profile.timeout or feedback["failed"]:
            return [self.result(action["request"], "Failed", "Stop remains unverified; retain session and independent emergency controls.")]
        return [self.result(action["request"], "Running", "Safing pending: accepted RPC alone does not verify physical stop.")]

    def safe_sample(self, sample, feedback):
        power = self.power_action
        power_settled = power is None or (power["terminal"] and sample["stamp"] > power["terminal_stamp"])
        return (power_settled and sample["instance"] == self.profile.expected_serial and sample["version"] == self.profile.expected_version
                and sample["time_sync"] and self.fresh(sample) and self.feedback_fresh(feedback) and not feedback["failed"]
                and feedback["complete"] and sample["power_off"] and not sample["powered"]
                and sample["velocity"] <= self.profile.stop_velocity_tolerance)

    def release(self, request):
        if self.sdk is None and not self.owned:
            return [self.event("released", request=request, result="Completed", message="Failed read-only startup cleaned; no robot control was acquired.")]
        if self.owned and not self.stop_verified:
            raise ReleaseDeferred("Control cannot be released until fresh SDK/state evidence verifies safing.")
        if self.owned:
            from bosdyn.client.exceptions import RetryableRpcError
            try:
                sample = self.read_sample()
                if self.stop_action.get("passive"):
                    valid = self.passive_safe_sample(sample)
                else:
                    valid = self.safe_sample(sample, self.sdk.feedback(self.stop_action["id"], stopping=True))
            except RetryableRpcError:
                valid = False
            if not valid or sample["stamp"] <= self.last_stop_stamp:
                self.stop_verified = False
                self.stop_count = 0
                raise ReleaseDeferred("Fresh safing state is required immediately before releasing control.")
            self.sdk.release()  # Failure retains session and possible ownership.
            self.owned = False
        self.sdk.close()
        self.sdk = None
        return [self.event("released", request=request, result="Completed", message="SDK ownership and session cleanup confirmed.")]

    def parent_closed(self):
        if self.sdk is not None:
            if self.owned:
                self.sdk.abandon_parent()
            else:
                with contextlib.suppress(Exception):
                    self.sdk.close()


def run(input_stream=None, output_stream=None, bridge=None):
    input_stream = input_stream or sys.stdin
    output_stream = output_stream or sys.stdout
    # Suppress SDK logging including background token/lease thread details. All
    # public diagnostics use the fixed messages above, never exception strings.
    logging.disable(logging.CRITICAL)
    if bridge is None:
        # Windows NumPy/OpenBLAS can deadlock during native import while another
        # thread is blocked reading a redirected stdin pipe (numpy/numpy#24290).
        # Warm it before the reader exists. No SDK/robot object is created here;
        # this process itself starts only on the operator's explicit Connect.
        try:
            with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
                import numpy  # noqa: F401
        except Exception:
            # Keep a missing/broken runtime cleanable with fixed diagnostics,
            # rather than retrying native imports after the reader starts.
            def unavailable_sdk():
                raise StartupError("runtime", "sdk_failure")
            bridge = SpotBridge(sdk_factory=unavailable_sdk)
        else:
            from spot_trainer import SpotTrainerBridge
            bridge = SpotTrainerBridge()
    normal, priority = queue.Queue(maxsize=64), queue.Queue(maxsize=8)
    parent_eof = threading.Event()

    def write_event(event):
        output_stream.write(json.dumps(event, allow_nan=False, separators=(",", ":")) + "\n")
        output_stream.flush()

    # A stage is emitted before its potentially blocking RPC. Progress never
    # grants readiness and does not reset the application's overall watchdog.
    bridge.startup_progress = write_event

    def read_requests():
        try:
            while True:
                line = input_stream.readline(MAX_LINE + 1)
                if not line:
                    break
                if len(line) > MAX_LINE:
                    while line and not line.endswith("\n"):
                        line = input_stream.readline(MAX_LINE + 1)
                    msg = None
                else:
                    try:
                        msg = json.loads(line, parse_constant=lambda _: (_ for _ in ()).throw(ValueError()))
                    except (ValueError, TypeError):
                        msg = None
                if isinstance(msg, dict) and msg.get("op") == "stop":
                    bridge.notice_stop(msg)
                    priority.put(msg)
                else:
                    normal.put(msg)
                line = ""
        finally:
            parent_eof.set()

    reader = threading.Thread(target=read_requests, daemon=True, name="Spot-H1-stdio-reader")
    reader.start()
    try:
        while True:
            try:
                # Start context first. Once bound, STOP bypasses queued reads/moves.
                if bridge.generation and not priority.empty():
                    msg = priority.get_nowait()
                else:
                    msg = normal.get(timeout=0.02)
            except queue.Empty:
                if parent_eof.is_set() and normal.empty() and priority.empty():
                    break
                if parent_eof.is_set() and not priority.empty():
                    msg = priority.get_nowait()
                else:
                    continue
            if msg is None:
                events = [bridge.event("error", result="Rejected", message="Malformed or oversized JSON request.")]
            else:
                # SDK print output must not corrupt stdout JSON or reveal credentials.
                with contextlib.redirect_stdout(io.StringIO()), contextlib.redirect_stderr(io.StringIO()):
                    events = bridge.handle(msg)
                if isinstance(msg, dict):
                    msg.pop("username", None)
                    msg.pop("password", None)
            for event in events:
                write_event(event)
            if any(event.get("kind") == "released" for event in events):
                break  # C# cleanup requires both the acknowledgement and process exit.
    finally:
        bridge.startup_progress = None
        bridge.parent_closed()


if __name__ == "__main__":
    run()
