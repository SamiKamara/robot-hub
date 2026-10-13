"""Narrow Spot H1 bridge. JSONL stdin/stdout; no robot contact before explicit connect.

SDK imports are lazy. Secrets enter through stdin only. SDK exception text and
protobufs are deliberately never printed. This is not a trainer/navigation bridge.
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

PROTOCOL = 1
SDK_VERSION = "5.2.0"
RPC_TIMEOUT = 3.0
STARTUP_TIMEOUT = 20.0  # Unity's Spot first-state watchdog is 25 s, including process launch.
MAX_LINE = 32768
STARTUP_STAGES = frozenset(("validation", "runtime", "authentication", "directory", "time_sync",
                            "identity", "state", "estop_config", "estop_status", "measurement_validation"))
STARTUP_CODES = frozenset(("starting", "sdk_failure", "rpc_timeout", "startup_timeout",
                           "invalid_configuration", "invalid_measurement", "interrupted"))


class BridgeError(Exception):
    """A fixed, secret-free public reason."""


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
        if raw.get("sdk_version") != SDK_VERSION or raw.get("expected_version") != SDK_VERSION:
            raise BridgeError("Motion requires the reviewed robot release to match the pinned SDK.")
        numeric = ("minimum", "maximum", "target", "rate", "maximum_delta", "timeout", "freshness", "tolerance",
                   "stop_velocity_tolerance")
        if not all(number(raw.get(k)) for k in numeric):
            raise BridgeError("Finite reviewed bounds, rate, timing and tolerances are required.")
        lo, hi, target = raw["minimum"], raw["maximum"], raw["target"]
        if not lo < hi or not lo <= target <= hi or not lo <= 0 <= hi:
            raise BridgeError("Pitch bounds must contain the target and neutral stand pitch.")
        if not all(raw[k] > 0 for k in numeric[3:]):
            raise BridgeError("Reviewed rate, timing and tolerances must be positive.")
        if raw["tolerance"] >= hi - lo:
            raise BridgeError("Position tolerance must be narrower than the reviewed range.")
        if type(raw.get("stop_samples")) is not int or not 2 <= raw["stop_samples"] <= 100:
            raise BridgeError("Use two to one hundred distinct fresh stop samples.")
        for key in ("preset", "expected_serial", "estop_config_id", "estop_endpoint_id"):
            if not isinstance(raw.get(key), str) or not raw[key].strip() or len(raw[key]) > 256:
                raise BridgeError("Reviewed preset and independent E-stop identifiers are required.")
        if raw["preset"] == "stand" or raw.get("stand_preset", "stand") != "stand":
            raise BridgeError("Reserve stand for the explicit supported stand test.")
        return cls(**{k: raw[k] for k in cls.__dataclass_fields__ if k in raw})


class SpotSDK:
    """Actual Boston Dynamics 5.2.0 calls, isolated for offline SDK doubles."""

    def __init__(self, clock=time.monotonic):
        self.robot = None
        self.lease = None
        self.keepalive = None
        self.lease_failed = threading.Event()
        self.stop_requested = threading.Event()
        self.acquire_state = "not_attempted"
        self.clock = clock
        self.startup_deadline = None
        self.startup_stage = "runtime"
        self.startup_progress = None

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
        sdk = bosdyn.client.create_standard_sdk("RobotHub-Spot-H1")
        self.robot = sdk.create_robot(host)
        self.read_rpc("authentication", lambda timeout: self.robot.authenticate(username, password, timeout=timeout))
        # ensure_client otherwise calls sync_with_directory with the SDK's 30 s
        # default timeout. Populate the directory explicitly with a bounded RPC.
        self.stage("directory")
        directory = self.robot.ensure_client(DirectoryClient.default_service_name)
        services = self.read_rpc("directory", directory.list)
        required = (RobotIdClient, RobotStateClient, EstopClient, LeaseClient, RobotCommandClient, TimeSyncClient)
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
        # No Lease.take/acquire, E-stop registration/config, power, motion or fault clearing.

    def sample(self):
        from bosdyn import geometry
        from bosdyn.api import estop_pb2, robot_state_pb2
        from bosdyn.client.frame_helpers import get_a_tform_b, ODOM_FRAME_NAME, BODY_FRAME_NAME
        self.check_stop_pending()
        ident = self.read_rpc("identity", self.id_client.get_id)  # fresh identity, not cached
        self.check_stop_pending()
        state = self.read_rpc("state", self.state_client.get_robot_state)
        self.check_stop_pending()
        config = self.read_rpc("estop_config", self.estop_client.get_config)
        self.check_stop_pending()
        estop = self.read_rpc("estop_status", self.estop_client.get_status)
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
        endpoints = [{"id": ep.endpoint.unique_id, "level_none": ep.stop_level == estop_pb2.ESTOP_LEVEL_NONE,
                      "age": seconds(ep.time_since_valid_response),
                      "timeout": seconds(ep.endpoint.timeout)} for ep in estop.endpoints]
        return {"instance": ident.serial_number, "version": f"{ver.major_version}.{ver.minor_version}.{ver.patch_level}",
                "position": geometry.to_euler_zxy(pose.rot.to_proto()).pitch, "pose": pose,
                "age_seconds": age, "stamp": seconds(state.kinematic_state.acquisition_timestamp),
                "velocity": max(abs(v) for v in velocity_values),
                "powered": state.power_state.motor_power_state == robot_state_pb2.PowerState.STATE_ON,
                "power_off": state.power_state.motor_power_state == robot_state_pb2.PowerState.STATE_OFF,
                "faulted": bool(state.behavior_fault_state.faults or state.system_fault_state.faults),
                "time_sync": self.robot.time_sync.endpoint.has_established_time_sync,
                "estop_none": estop.stop_level == estop_pb2.ESTOP_LEVEL_NONE,
                "estop_config_id": config.unique_id, "estop_endpoints": endpoints}

    def check_stop_pending(self):
        if self.stop_requested.is_set():
            raise PollInterrupted()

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
                                       warnings=False, on_failure_callback=lambda _: self.lease_failed.set())

    def control_alive(self):
        return self.lease is not None and self.keepalive is not None and self.keepalive.is_alive() and not self.lease_failed.is_set()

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

    def safe_stop(self):
        from bosdyn.client.robot_command import RobotCommandBuilder
        # This is a reviewed safing operation: safe position, then motor power off.
        # Freeze has no balancing control and is never used here.
        return self.command_client.robot_command(RobotCommandBuilder.safe_power_off_command(), timeout=RPC_TIMEOUT)

    def feedback(self, command_id, stopping=False):
        from bosdyn.api import basic_command_pb2
        self.check_stop_pending()
        response = self.command_client.robot_command_feedback(command_id, timeout=RPC_TIMEOUT)
        if stopping:
            full = response.feedback.full_body_feedback
            status = full.status
            complete = full.safe_power_off_feedback.status == basic_command_pb2.SafePowerOffCommand.Feedback.STATUS_POWERED_OFF
        else:
            mobility = response.feedback.synchronized_feedback.mobility_command_feedback
            status = mobility.status
            complete = mobility.stand_feedback.status == basic_command_pb2.StandCommand.Feedback.STATUS_IS_STANDING
        age = self.robot.time_sec() - seconds(response.header.response_timestamp)
        processing = status == basic_command_pb2.RobotCommandFeedbackStatus.STATUS_PROCESSING
        return {"complete": complete and processing, "failed": not processing, "age_seconds": age}

    def release(self):
        # Confirm ReturnLease RPC before stopping keepalive or disposing the session.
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
        self.seen_requests = set()
        self.last_stop_stamp = None
        self.stop_count = 0
        self.incoming_stop = threading.Event()
        self.acquire_refused = False
        self.was_motion_ready = False
        self.startup_stage = "validation"
        self.startup_progress = None
        self.pending_stop_generations = set()
        self.stop_lock = threading.Lock()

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
                     "instance", "host", "username", "password", "profile"}
            msg = {k: v for k, v in msg.items() if k not in known or v not in (None, "")}
            request = msg.get("request", "")
            if not isinstance(request, str) or len(request) > 256:
                raise BridgeError("Invalid request identifier.")
            op = msg.get("op")
            if op == "connect" and not self.generation:
                generation = msg.get("generation", "")
                if (isinstance(generation, str) and re.fullmatch(r"[a-fA-F0-9]{32}", generation)
                        and msg.get("robot") == "spot" and msg.get("application") == "exercise-trainer"):
                    # Even failed read-only startup has a matching, cleanable generation.
                    self.bind_generation(generation)
                    self.instance = msg.get("instance", "")
            allowed = {"connect": {"protocol", "op", "generation", "robot", "application", "instance", "host", "username", "password", "profile"},
                       "poll": {"protocol", "op", "generation"},
                       "acquire": {"protocol", "op", "generation", "request"},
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
        except StartupError as error:
            return [self.startup_event(error.stage, error.code)]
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
        if msg.get("robot") != "spot" or msg.get("application") != "exercise-trainer":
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
            sdk.connect(host, msg["username"], msg["password"])
            if self.incoming_stop.is_set():
                raise PollInterrupted()
            if self.clock() >= deadline:
                raise StartupError(self.startup_stage, "startup_timeout")
            sample = self.read_sample()
            self.report_startup("measurement_validation")
            if self.incoming_stop.is_set():
                raise PollInterrupted()
            if self.clock() >= deadline:
                raise StartupError("measurement_validation", "startup_timeout")
            # Invalid/stale first measurements cannot be presented as a successful
            # connection. This does not relax any reviewed motion readiness gate.
            if (not self.fresh(sample) or not sample["time_sync"] or
                    not isinstance(sample["instance"], str) or not sample["instance"] or
                    not isinstance(sample["version"], str) or not sample["version"]):
                raise StartupError("measurement_validation", "invalid_measurement")
            self.sample = sample
            event = self.state_event(sample)
            sdk.startup_deadline = None
            sdk.startup_progress = None
            return [event]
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
        endpoint = next((e for e in sample["estop_endpoints"] if e["id"] == profile.estop_endpoint_id), None)
        return (endpoint is not None and endpoint["level_none"] and number(endpoint["age"])
                and number(endpoint["timeout"]) and endpoint["timeout"] > 0
                and 0 <= endpoint["age"] < min(endpoint["timeout"], profile.freshness))

    def fresh(self, sample):
        freshness = self.profile.freshness if self.profile else RPC_TIMEOUT
        return (number(self.sample_age(sample)) and 0 <= self.sample_age(sample) <= freshness
                and number(sample["stamp"]) and number(sample["position"]) and number(sample["velocity"]))

    def read_sample(self):
        sample = self.sdk.sample()
        sample["received_at"] = self.clock()
        return sample

    def sample_age(self, sample):
        age = sample["age_seconds"]
        if not number(age):
            return float("nan")
        elapsed = self.clock() - sample.get("received_at", self.clock())
        return age + elapsed if number(elapsed) and elapsed >= 0 else float("nan")

    def capability(self, sample):
        return bool(self.profile and sample["instance"] == self.profile.expected_serial
                    and sample["version"] == self.profile.expected_version and sample["time_sync"]
                    and self.fresh(sample) and self.profile.minimum <= sample["position"] <= self.profile.maximum)

    def ready(self, sample, powered=True):
        return bool(self.capability(sample) and self.estop_ready(sample) and not sample["faulted"]
                    and (not powered or sample["powered"]) and self.owned and self.sdk.control_alive()
                    and not self.stopped and not self.faulted)

    def state_event(self, sample):
        self.sequence += 1
        # Invalid scalars never enter JSON or the Unity clock mapping.
        measured_age = self.sample_age(sample)
        age = measured_age if number(measured_age) and measured_age >= 0 else RPC_TIMEOUT + 1
        position = sample["position"] if number(sample["position"]) else 0.0
        endpoints = ",".join(e["id"] for e in sample["estop_endpoints"])
        if self.ready(sample):
            self.was_motion_ready = True
        return self.event("state", sequence=self.sequence, instance=self.instance, version=sample["version"],
            position=position, age_seconds=age, capability=self.capability(sample), control_ready=self.ready(sample),
            control_owned=bool(self.owned and self.sdk is not None and self.sdk.control_alive()),
            summary=f"Actual serial {sample['instance']}; SDK {SDK_VERSION}; measured body pitch {position:.5f} rad; motors {'on' if sample['powered'] else 'off/unknown'}; "
                    f"time sync {'ready' if sample['time_sync'] else 'unavailable'}; "
                    f"E-stop {'clear' if sample['estop_none'] else 'blocking'}; "
                    f"faults {'present' if sample['faulted'] else 'none'}; "
                    f"max measured velocity component {sample['velocity']:.6f}; "
                    f"E-stop config {sample['estop_config_id']}; endpoint IDs {endpoints}; "
                    f"{'control held' if self.owned else 'read-only'}; trainer actions disabled" +
                    (f"; {self.profile_reason}" if not self.profile else ""))

    def require_sdk(self):
        if self.sdk is None:
            raise BridgeError("Explicit Spot connection is required.")

    def acquire(self, request):
        self.require_sdk()
        if self.stopped or self.faulted or self.owned:
            raise BridgeError("A stopped, failed or owning session cannot acquire new control.")
        sample = self.read_sample()
        if not self.capability(sample) or not self.estop_ready(sample) or sample["faulted"]:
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

    def move(self, request, preset):
        self.require_sdk()
        if not request or request in self.seen_requests:
            raise BridgeError("Motion requires a new nonempty request identifier; movement is never replayed.")
        if self.active is not None:
            raise BridgeError("Only one operator movement may be in flight.")
        sample = self.read_sample()
        if not self.ready(sample):
            raise BridgeError("Fresh physical profile, power, lease and independent E-stop readiness are required.")
        if preset not in (self.profile.stand_preset, self.profile.preset):
            raise BridgeError("Only the reviewed stand or body-pitch preset is allowed.")
        target = 0.0 if preset == self.profile.stand_preset else self.profile.target
        if abs(target - sample["position"]) > self.profile.maximum_delta:
            raise BridgeError("The selected movement exceeds the reviewed single-test displacement.")
        if preset == self.profile.preset and abs(self.profile.target - sample["position"]) / self.profile.rate >= self.profile.timeout:
            raise BridgeError("Reviewed pitch/rate cannot complete inside the command timeout.")
        self.seen_requests.add(request)  # Before RPC: ambiguous dispatch is never replayed.
        self.active = {"request": request, "id": None, "started": self.clock(), "preset": preset,
                       "sample_stamp": sample["stamp"]}
        self.active["id"] = self.sdk.stand() if preset == self.profile.stand_preset else self.sdk.pose(sample, self.profile)
        return [self.result(request, "Accepted", "Spot command accepted; physical completion is pending.")]

    def poll(self):
        self.require_sdk()
        sample = self.read_sample()
        self.sample = sample
        events = []
        if self.stop_action is not None and not self.stop_verified:
            events.extend(self.poll_stop(sample))
        elif self.stop_verified and self.stop_action is not None:
            feedback = self.sdk.feedback(self.stop_action["id"], stopping=True)
            if not self.safe_sample(sample, feedback):
                self.stop_verified = False
                self.stop_count = 0
                events.append(self.result(self.stop_action["request"], "Failed", "Previously verified safing state changed; cleanup remains blocked."))
        elif self.active is not None:
            action = self.active
            if not self.ready(sample) or self.clock() - action["started"] >= self.profile.timeout:
                self.active = None
                self.faulted = True
                events.append(self.result(action["request"], "Failed", "Movement readiness was lost or command timed out; stop remains required."))
            else:
                feedback = self.sdk.feedback(action["id"])
                if not self.fresh(sample) or not self.feedback_fresh(feedback) or feedback["failed"]:
                    self.active = None
                    self.faulted = True
                    events.append(self.result(action["request"], "Failed", "Fresh SDK command feedback did not confirm progress; stop remains required."))
                elif feedback["complete"] and sample["stamp"] > action["sample_stamp"] and abs(sample["position"] -
                        (0.0 if action["preset"] == self.profile.stand_preset else self.profile.target)) <= self.profile.tolerance:
                    self.active = None
                    events.append(self.result(action["request"], "Completed", "Fresh SDK stand feedback and measured body pose confirm completion."))
                else:
                    events.append(self.result(action["request"], "Running", "Awaiting SDK stand feedback and measured body pose."))
        elif self.owned and not self.stopped and (not self.sdk.control_alive() or not self.capability(sample)
                or not self.estop_ready(sample) or sample["faulted"] or
                (self.was_motion_ready and not sample["powered"])):
            self.faulted = True
            events.append(self.event("error", result="Failed", message="Physical readiness or lease keepalive was lost; motion stays disabled and stop is unverified."))
        return [self.state_event(sample)] + events

    def feedback_fresh(self, feedback):
        return number(feedback["age_seconds"]) and 0 <= feedback["age_seconds"] <= self.profile.freshness

    def stop(self, request):
        if not request:
            raise BridgeError("Stop requires a nonempty request identifier.")
        self.stopped = True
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
            if self.stop_action["id"] is None:
                raise BridgeError("Stop delivery is ambiguous; use independent emergency controls and resolve ownership.")
            return self.poll()
        self.stop_action = {"request": request, "id": None, "started": self.clock()}
        self.last_stop_stamp = self.sample["stamp"] if self.sample else None
        self.stop_action["id"] = self.sdk.safe_stop()
        return [self.result(request, "Accepted", "Safe power-off accepted; await fresh powered-off feedback and state.")]

    def poll_stop(self, sample):
        action = self.stop_action
        if action["id"] is None:
            return []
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
        return (sample["instance"] == self.profile.expected_serial and sample["version"] == self.profile.expected_version
                and sample["time_sync"] and self.fresh(sample) and self.feedback_fresh(feedback) and not feedback["failed"]
                and feedback["complete"] and sample["power_off"] and not sample["powered"]
                and sample["velocity"] <= self.profile.stop_velocity_tolerance)

    def release(self, request):
        if self.sdk is None and not self.owned:
            return [self.event("released", request=request, result="Completed", message="Failed read-only startup cleaned; no robot control was acquired.")]
        if self.owned and not self.stop_verified:
            raise BridgeError("Control cannot be released until fresh SDK/state evidence verifies safing.")
        if self.owned:
            sample = self.read_sample()
            feedback = self.sdk.feedback(self.stop_action["id"], stopping=True)
            if not self.safe_sample(sample, feedback) or sample["stamp"] <= self.last_stop_stamp:
                self.stop_verified = False
                self.stop_count = 0
                raise BridgeError("Fresh safing state is required immediately before releasing control.")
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
    bridge = bridge or SpotBridge()
    # Suppress SDK logging including background token/lease thread details. All
    # public diagnostics use the fixed messages above, never exception strings.
    logging.disable(logging.CRITICAL)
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
