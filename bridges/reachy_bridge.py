"""Robot Hub's narrow Reachy 1 operator bridge; JSONL stdio, no auto-connect.

The H1 base client reads ConfigService/JointService and sends one reviewed
joint target. It never imports the high-level ReachySDK, restarts services, toggles
compliance, runs trajectories, or treats process exit as physical stop evidence.
The P09 subclass adds separately reviewed multi-joint trainer preparation/sequences.
"""
from __future__ import annotations

import hashlib
import importlib.metadata
import json
import math
import queue
import re
import sys
import threading
import time
from dataclasses import dataclass
from wired_discovery import select, split_endpoint, reachy_mdns_peers, CheckedClient, NetworkSelectionError

PROTOCOL = 1
RPC_TIMEOUT = 1.0
REACHY_2023_MAX_CLOCK_LEAD = 5.0
REACHY_CLOCK_PROBE_MAX_RTT = 0.1
ETHERNET_BOOT_SECONDS = 120.0
ETHERNET_RETRY_SECONDS = 5.0
# Allow the directed TCP probe to outlast ARP retries, then verify three SDK reads.
ETHERNET_SEARCH_SECONDS = 9.0
PINNED = {"reachy-sdk-api": "0.7.3", "grpcio": "1.76.0", "protobuf": "6.33.5"}


class Refusal(Exception):
    """A fixed, non-secret diagnostic safe to send to the host."""


def number(value, label):
    if isinstance(value, bool) or not isinstance(value, (int, float)) or not math.isfinite(value):
        raise Refusal("Invalid numeric profile field: " + label)
    return float(value)


def identifier(value, label):
    if not isinstance(value, str) or not re.fullmatch(r"[A-Za-z0-9_.:/ -]{1,128}", value):
        raise Refusal("Invalid " + label)
    return value


def fingerprint(joints):
    text = "\n".join(f"{name}:{uid}" for name, uid in sorted(joints.items()))
    return hashlib.sha256(text.encode("ascii")).hexdigest()


@dataclass(frozen=True)
class Sample:
    position: float
    compliant: bool | None
    source_time: float
    received: float
    goal: float | None = None


class ReachyRpcClient:
    """Audited unary API adapter; no background command publisher or retries."""
    def __init__(self, endpoint):
        if not isinstance(endpoint, str) or not re.fullmatch(r"[A-Za-z0-9.-]+:[0-9]{1,5}", endpoint):
            raise Refusal("Enter a verified Reachy host:service-port endpoint")
        if not 1 <= int(endpoint.rsplit(":", 1)[1]) <= 65535:
            raise Refusal("Invalid Reachy service port")
        for package, pin in PINNED.items():
            if importlib.metadata.version(package) != pin:
                raise Refusal("Reachy runtime dependency does not match its pinned version")
        import grpc
        from google.protobuf import empty_pb2, wrappers_pb2
        from reachy_sdk_api import joint_pb2, joint_pb2_grpc, config_pb2_grpc
        self.grpc, self.pb, self.empty, self.wrappers = grpc, joint_pb2, empty_pb2, wrappers_pb2
        self.channel = grpc.insecure_channel(endpoint, options=(
            ("grpc.enable_retries", 0), ("grpc.enable_http_proxy", 0),
            ("grpc.max_receive_message_length", 1048576),
        ))
        self.stub = joint_pb2_grpc.JointServiceStub(self.channel)
        self.config = config_pb2_grpc.ConfigServiceStub(self.channel)
        self.joints = {}
        self.generation = 0
        self.response_clock_offset = None
        self.last_response_stamp = 0.0

    def discover(self):
        response = self.stub.GetAllJointsId(self.empty.Empty(), timeout=RPC_TIMEOUT, wait_for_ready=False)
        if not response.names or len(response.names) > 64 or len(response.names) != len(response.uids):
            raise Refusal("Invalid joint identity response")
        if len(set(response.names)) != len(response.names) or len(set(response.uids)) != len(response.uids):
            raise Refusal("Duplicate joint identity response")
        self.joints = {identifier(name, "joint name"): int(uid) for name, uid in zip(response.names, response.uids)}
        generation = 0
        try:
            config = self.config.GetReachyConfig(self.empty.Empty(), timeout=RPC_TIMEOUT, wait_for_ready=False)
            generation = int(config.generation)
        except self.grpc.RpcError as exc:
            # Old servers may not implement config discovery; they remain read-only.
            if exc.code() != self.grpc.StatusCode.UNIMPLEMENTED:
                raise
        self.generation = generation
        version = "reachy1-generation-" + (str(generation) if generation > 0 else "unknown")
        return self.joints, version

    def read(self):
        pb = self.pb
        started = time.monotonic()
        response = self.stub.GetJointsState(pb.JointsStateRequest(
            ids=[pb.JointId(name=n) for n in self.joints],
            requested_fields=[pb.PRESENT_POSITION, pb.COMPLIANT, pb.GOAL_POSITION],
        ), timeout=RPC_TIMEOUT, wait_for_ready=False)
        received = time.monotonic()
        wall_received = time.time()
        source_time = response.timestamp.seconds + response.timestamp.nanos / 1e9
        if len(response.ids) != len(response.states):
            raise Refusal("Mismatched joint-state identities")
        by_uid = {uid: name for name, uid in self.joints.items()}
        values = {}
        for joint_id, state in zip(response.ids, response.states):
            identity = joint_id.WhichOneof("id")
            name = joint_id.name if identity == "name" else by_uid.get(joint_id.uid) if identity == "uid" else None
            if name not in self.joints or name in values or not state.HasField("present_position"):
                raise Refusal("Incomplete or duplicate joint-state response")
            position = number(state.present_position.value, "physical position")
            compliant = state.compliant.value if state.HasField("compliant") else None
            goal = number(state.goal_position.value, "physical goal") if state.HasField("goal_position") else None
            values[name] = (position, compliant, goal)
        if set(values) != set(self.joints):
            raise Refusal("Missing requested joint-state response")
        source_time = self.align_response_stamp(source_time, wall_received, received - started)
        return {name: Sample(position, compliant, source_time, received, goal)
                for name, (position, compliant, goal) in values.items()}

    def align_response_stamp(self, stamp, wall_received, round_trip):
        if self.generation != 2023 or stamp <= 0:
            return stamp
        if self.response_clock_offset is None:
            # Reachy 2023 stamps the RPC reply. Bind a small clock lead once,
            # using a fast, complete startup read. Never make old data younger.
            lead = stamp - wall_received
            self.response_clock_offset = (
                lead if 0.1 < lead <= REACHY_2023_MAX_CLOCK_LEAD
                and round_trip <= REACHY_CLOCK_PROBE_MAX_RTT else 0.0
            )
        if self.response_clock_offset:
            if stamp <= self.last_response_stamp:
                return 0.0
            self.last_response_stamp = stamp
        return stamp - self.response_clock_offset

    def command(self, joint, position, rate):
        # Deliberately omit compliant/torque/PID fields. The operator prepares the
        # stiff starting pose using the lab's supported procedure before arming.
        cmd = self.pb.JointCommand(id=self.pb.JointId(name=joint),
            goal_position=self.wrappers.FloatValue(value=position),
            speed_limit=self.wrappers.FloatValue(value=rate))
        ack = self.stub.SendJointsCommands(self.pb.JointsCommand(commands=[cmd]),
            timeout=RPC_TIMEOUT, wait_for_ready=False)
        if not ack.success:
            raise Refusal("Reachy rejected the joint command; physical state requires verification")

    def close(self):
        self.channel.close()


class ReachyBridge:
    def __init__(self, client_factory=ReachyRpcClient, clock=time.monotonic, wall=time.time, network_sink=None):
        self.client_factory, self.clock, self.wall = client_factory, clock, wall
        self.client = None
        self.generation = ""
        self.sequence = 0
        self.instance = ""
        self.version = ""
        self.joints = {}
        self.samples = {}
        self.profile = {}
        self.profile_error = "No reviewed motion profile; read-only connection"
        self.active = None
        self.request_cache = {}
        self.ever_commanded = False
        self.stop_verified = False
        self.verified_hold = None
        self.stopping = None
        self.disarmed = False
        self.stop_pending = threading.Event()
        self.released = False
        self.pending_stops=set()
        self.network_selection=None
        self.network_events=[]
        self.network_sink = network_sink or self.network_events.extend
        self.network_update = None

    def network_notice(self,result,endpoint='',source=''):
        self.network_sink([dict(self.output('network'),result=result,network_endpoint=endpoint,network_source=source)])

    def take_network_events(self):
        events = self.network_events[:]
        self.network_events.clear()
        return events

    def notice_stop(self,msg):
        generation=msg.get('generation')
        if isinstance(generation,str) and re.fullmatch(r'[a-fA-F0-9]{32}',generation):
            if len(self.pending_stops)<8:self.pending_stops.add(generation)
            if generation==self.generation:self.stop_pending.set()

    def matches_ethernet_identity(self, joints, version):
        if not any(name in joints for name in ('neck_yaw','head_yaw','l_shoulder_pitch','r_shoulder_pitch','r_elbow_pitch')):
            return False
        profile = getattr(self, 'trainer', None) or self.profile
        expected = profile.get('joint_fingerprint') or profile.get('expected_joint_fingerprint')
        return (not expected or expected == fingerprint(joints)) and (not profile.get('expected_version') or profile['expected_version'] == version)

    @staticmethod
    def has_ethernet_positions(joints, samples):
        return bool(joints) and samples.keys() == joints.keys() and all(math.isfinite(sample.position) for sample in samples.values())

    def ethernet_probe(self, host, port):
        # Only audited public joint/config reads, with no stiffness or motion writes.
        client = self.client_factory(f'{host}:{port}')
        try:
            joints, version = client.discover()
            if not self.matches_ethernet_identity(joints, version) or self.stop_pending.is_set():
                return False
            return self.has_ethernet_positions(joints, client.read())
        finally:
            client.close()

    def check_startup_stop(self):
        if self.stop_pending.is_set():
            raise NetworkSelectionError('Reachy connection cancelled by STOP.')

    def select_network(self, saved, plan):
        self.check_startup_stop()
        ethernet_first = isinstance(plan, dict) and plan.get('ethernet_first') is True
        endpoint_override = plan.get('ethernet_host', '') if ethernet_first else ''
        if endpoint_override and split_endpoint(endpoint_override, 'reachy')[0] is None:
            raise NetworkSelectionError('Enter a valid Reachy Ethernet IPv4 address with an optional service port.')
        if not ethernet_first or not (endpoint_override or plan.get('physical_link') or plan.get('interfaces')):
            return select('reachy', saved, plan, self.ethernet_probe, stop=self.stop_pending,
                notify=self.network_notice if isinstance(plan, dict) and 'ethernet_first' in plan else None)

        # A saved Ethernet override pins this attempt to the lab cable and can
        # wait for Windows to discover the adapter after startup.
        self.network_notice('CheckingEthernet')
        deadline = self.clock() + ETHERNET_BOOT_SECONDS
        waiting = False

        def report(result, endpoint=''):
            if result in ('EthernetTimeout', 'AmbiguousEthernet'):
                self.network_notice(result, endpoint)

        while True:
            result = select('reachy', saved, plan, self.ethernet_probe, stop=self.stop_pending,
                notify=report, budget=ETHERNET_SEARCH_SECONDS, resolve=reachy_mdns_peers)
            self.check_startup_stop()
            if result.source:
                return result
            remaining = deadline - self.clock() - ETHERNET_SEARCH_SECONDS
            if remaining <= 0:
                if endpoint_override:
                    self.network_notice('ReachyWiredUnavailable')
                    raise NetworkSelectionError('Reachy did not answer with complete joint readback at the configured Ethernet endpoint.')
                self.network_notice('EthernetUnavailable')
                return result
            if not waiting:
                self.network_notice('WaitingForReachyEthernet')
                waiting = True
            self.stop_pending.wait(min(ETHERNET_RETRY_SECONDS, remaining))
            self.check_startup_stop()
            update = self.network_update
            if update is not None and update[0] == self.generation:
                plan = update[1]
                if endpoint_override:
                    plan = dict(plan, ethernet_host=endpoint_override)
                elif not plan.get('physical_link') and not plan.get('interfaces'):
                    self.network_notice('NoEthernet')
                    return result

    def output(self, kind, request="", result="", message=""):
        self.sequence += 1
        joint = self.profile.get("joint", "")
        sample = self.samples.get(joint) or next(iter(self.samples.values()), None)
        source_age = self.wall() - sample.source_time if sample and sample.source_time > 0 else 1e9
        age = max(self.clock() - sample.received, source_age) if sample else 1e9
        summary = "; ".join(f"{name}={s.position:.5f} rad" for name, s in self.samples.items())
        return {"protocol": PROTOCOL, "generation": self.generation, "kind": kind,
            "request": request, "sequence": self.sequence, "instance": self.instance,
            "version": self.version, "position": sample.position if sample else 0.0,
            "age_seconds": max(0.0, age), "capability": bool(self.client and not self.profile_error),
            "control_ready": self.control_ready(), "result": result, "message": message,
            "summary": summary + "; joint fingerprint=" + fingerprint(self.joints),
            "joint_fingerprint": fingerprint(self.joints), "units": "rad",
            "motion_possible": self.ever_commanded and not self.stop_verified}

    def validate_profile(self):
        p = self.profile
        for key in ("reviewed", "stop_reviewed", "identity_reviewed"):
            if p.get(key) is not True:
                raise Refusal("Motion profile requires operator review: " + key)
        if "unknown" in self.version or p.get("expected_version") != self.version:
            raise Refusal("Actual Reachy generation identity is not matched by the reviewed profile")
        if p.get("expected_joint_fingerprint") != fingerprint(self.joints):
            raise Refusal("Reviewed joint identity fingerprint does not match readback")
        if p.get("units") != "rad" or p.get("joint") not in self.joints:
            raise Refusal("A discovered joint and radian units must be reviewed")
        identifier(p.get("preset"), "preset")
        for key in ("minimum", "maximum", "target", "rate", "timeout", "freshness", "tolerance", "maximum_delta", "stop_interval", "stop_tolerance"):
            p[key] = number(p.get(key), key)
        if not p["minimum"] < p["maximum"] or not p["minimum"] <= p["target"] <= p["maximum"]:
            raise Refusal("Reviewed target is outside the physical joint bounds")
        if not all(p[k] > 0 for k in ("rate", "timeout", "freshness", "tolerance", "maximum_delta", "stop_interval", "stop_tolerance")):
            raise Refusal("Reviewed rates, deadlines, tolerances and displacement must be positive")
        # These are software protocol ceilings, not safe hardware motion defaults.
        if not 1 <= p["timeout"] <= 60 or not 0.1 <= p["freshness"] <= 5 or not 0.05 <= p["stop_interval"] <= 1:
            raise Refusal("Reviewed timing exceeds bridge protocol bounds")
        if p["tolerance"] * 2 >= p["maximum_delta"] or p["maximum_delta"] > p["maximum"] - p["minimum"]:
            raise Refusal("Reviewed tolerance/displacement does not define a bounded test")
        if type(p.get("stop_samples")) is not int or not 3 <= p["stop_samples"] <= 20:
            raise Refusal("Review 3 to 20 independent stable physical stop samples")

    def fresh(self, sample, advancing_after=None):
        p = self.profile
        if self.clock() - sample.received > p.get("freshness", 0):
            return False
        # The SDK response timestamp and local receipt must both be recent.
        age = self.wall() - sample.source_time
        if sample.source_time <= 0 or age < -0.1 or age > p.get("freshness", 0):
            return False
        return advancing_after is None or sample.source_time > advancing_after

    def control_ready(self):
        if not self.client or self.profile_error or self.disarmed:
            return False
        s = self.samples.get(self.profile.get("joint"))
        return bool(s and self.fresh(s) and s.compliant is False and
            self.profile["minimum"] <= s.position <= self.profile["maximum"])

    def ready(self):
        if not self.control_ready() or self.active or self.stopping or self.stop_pending.is_set():
            return False
        s = self.samples[self.profile["joint"]]
        return abs(self.profile["target"] - s.position) <= self.profile["maximum_delta"]

    def process(self, msg):
        request = msg.get("request", "") if isinstance(msg, dict) else ""
        try:
            if not isinstance(msg, dict) or msg.get("protocol") != PROTOCOL:
                raise Refusal("Unsupported bridge protocol")
            op = msg.get("op")
            if op == "connect":
                if self.client or self.released:
                    raise Refusal("Bridge cannot reconnect an unreleased session")
                if msg.get("robot") != "reachy" or msg.get("application") != "personal-trainer":
                    raise Refusal("Robot/application does not match this bridge")
                if not isinstance(msg.get("generation"), str) or not re.fullmatch(r"[a-fA-F0-9]{32}", msg["generation"]):
                    raise Refusal("Invalid session generation")
                self.generation = msg["generation"]
                if self.generation in self.pending_stops:self.stop_pending.set()
                self.instance = identifier(msg.get("instance"), "robot instance")
                if not isinstance(msg.get("profile", {}), dict):
                    raise Refusal("Invalid reviewed profile")
                self.profile = dict(msg.get("profile", {}))
                self.network_selection = self.select_network(msg.get('host'), msg.get('network'))
                self.check_startup_stop()
                self.network_selection.ensure()
                raw_client=self.client_factory(self.network_selection.endpoint)
                self.client=CheckedClient(raw_client,self.network_selection) if self.network_selection.source else raw_client
                self.joints, self.version = self.client.discover()
                self.check_startup_stop()
                self.samples = self.client.read()
                self.check_startup_stop()
                if self.network_selection.source:
                    self.network_selection.ensure()
                    if not self.matches_ethernet_identity(self.joints, self.version) or not self.has_ethernet_positions(self.joints, self.samples):
                        raise NetworkSelectionError('Reachy identity or joint positions changed during Ethernet startup.')
                    self.network_notice('EthernetSelected', self.network_selection.endpoint, self.network_selection.source)
                try:
                    self.validate_profile()
                    self.profile_error = ""
                except Refusal as exc:
                    self.profile_error = str(exc)
                return self.take_network_events()+[self.output("state", message=self.profile_error or "Read-only connected; reviewed operator test available")]
            if msg.get("generation") != self.generation:
                raise Refusal("Stale session generation rejected")
            if not self.client and msg.get("op") in ("stop", "release") and not self.ever_commanded:
                identifier(request, "request ID")
                self.disarmed = True
                self.stop_pending.clear()
                if msg["op"] == "release":
                    self.released = True
                    return [self.output("released", request, "Completed", "Failed read-only startup cleaned up; no motion or control was acquired")]
                return [self.output("result", request, "ReadOnlyClosed", "Read-only startup: no motion was commanded by this bridge")]
            if not self.client:
                raise Refusal("Reachy is not connected")
            if op == "poll":
                return self.poll()
            if op not in ("move", "stop", "release"):
                raise Refusal("Unsupported Reachy bridge operation")
            identifier(request, "request ID")
            if request in self.request_cache:
                old_op, reply = self.request_cache[request]
                if old_op != op:
                    raise Refusal("Request ID already belongs to another operation")
                if op == "stop" and reply.get("result") == "StopVerified":
                    self.samples = self.client.read()
                    if not self.current_hold_verified(require_advance=True):
                        self.stop_verified = False
                        raise Refusal("Retained STOP evidence is no longer fresh; verify STOP again before release")
                # Refresh sequence to keep duplicates observable without a second RPC.
                reply = dict(reply, sequence=self.sequence + 1)
                self.sequence += 1
                return [reply]
            if len(self.request_cache) >= 512:
                raise Refusal("Request history full; close this session before further actions")
            if op == "move":
                self.samples = self.client.read()
                if not self.ready() or msg.get("preset") != self.profile.get("preset"):
                    raise Refusal(self.profile_error or "Reviewed preset or fresh stiff starting state is not ready")
                start = self.clock()
                self.active = {"request": request, "started": start, "stable": [], "last_time": self.samples[self.profile["joint"]].source_time}
                # Set ambiguity flags BEFORE issuing a potentially delivered RPC.
                self.ever_commanded = True
                self.stop_verified = False
                self.client.command(self.profile["joint"], self.profile["target"], self.profile["rate"])
                reply = self.output("result", request, "Accepted", "One bounded joint goal acknowledged; awaiting physical feedback")
            elif op == "stop":
                self.disarmed = True
                self.active = None
                self.stop_pending.clear()
                if not self.ever_commanded:
                    reply = self.output("result", request, "ReadOnlyClosed", "Read-only session: no motion was commanded by this bridge")
                else:
                    self.samples = self.client.read()
                    s = self.samples[self.profile["joint"]]
                    if not self.fresh(s) or s.compliant is not False or not self.profile["minimum"] <= s.position <= self.profile["maximum"]:
                        raise Refusal("Cannot issue reviewed hold STOP from unverified physical state; use independent lab stop")
                    self.stop_verified = False
                    self.stopping = {"request": request, "started": self.clock(), "target": s.position, "stable": [], "last_time": s.source_time}
                    self.client.command(self.profile["joint"], s.position, self.profile["rate"])
                    reply = self.output("result", request, "Running", "Hold STOP acknowledged; awaiting independent fresh stable joint feedback")
            else:
                if self.ever_commanded and not self.stop_verified:
                    raise Refusal("Physical STOP remains unresolved; release is blocked")
                if self.ever_commanded:
                    self.samples = self.client.read()
                    if not self.current_hold_verified(require_advance=True):
                        self.stop_verified = False
                        raise Refusal("Physical hold changed or STOP evidence expired; release is blocked")
                self.client.close()
                self.client = None
                self.released = True
                reply = self.output("released", request, "Completed", "Local channel released; compliance unchanged")
            self.request_cache[request] = (op, reply)
            return [reply]

        except NetworkSelectionError as exc:
            self.disarmed=True
            return self.take_network_events()+[self.output('error',request,'Failed',str(exc))]
        except Refusal as exc:
            reply = self.output("result", request, "Rejected", str(exc))
            if request and isinstance(msg, dict) and msg.get("op") == "move" and request not in self.request_cache:
                self.request_cache[request] = ("move", reply)
            return self.take_network_events()+[reply]
        except Exception:
            # Never serialize a raw RPC/import exception, remote detail, path or input.
            self.disarmed = True
            self.stop_verified = False
            self.active = None
            reply = self.output("error", request, "Failed", "Reachy API operation failed; verify connection/runtime and independent stop")
            if request and isinstance(msg, dict) and msg.get("op") in ("move", "stop"):
                self.request_cache[request] = (msg["op"], reply)
            return self.take_network_events()+[reply]

    def poll(self):
        self.samples = self.client.read()
        replies = []
        if self.stop_verified and not self.current_hold_verified():
            self.stop_verified = False
            replies.append(self.output("error", result="Failed", message="Physical hold changed or STOP evidence expired; release remains blocked"))
        tracking = self.stopping or self.active
        if tracking:
            p = self.profile
            s = self.samples[p["joint"]]
            target = tracking.get("target", p["target"])
            tolerance = p["stop_tolerance"] if self.stopping else p["tolerance"]
            within = self.fresh(s, tracking["last_time"]) and s.compliant is False and s.goal is not None and abs(s.goal - target) <= tolerance and abs(s.position - target) <= tolerance
            tracking["last_time"] = max(tracking["last_time"], s.source_time)
            if within:
                stable = tracking["stable"]
                if not stable or self.clock() - stable[-1][0] >= p["stop_interval"]:
                    stable.append((self.clock(), s.position))
                if stable and max(pos for _, pos in stable) - min(pos for _, pos in stable) > tolerance:
                    stable[:] = []
            else:
                tracking["stable"][:] = []
            if len(tracking["stable"]) >= p["stop_samples"]:
                result = "StopVerified" if self.stopping else "Completed"
                message = "Fresh stable physical hold feedback verified" if self.stopping else "Reviewed target completed from fresh stable physical feedback"
                if self.stopping:
                    self.stop_verified = True
                    self.verified_hold = {"target": target, "verified": self.clock(), "stamp": s.source_time}
                reply = self.output("result", tracking["request"], result, message)
                operation = "stop" if self.stopping else "move"
                self.request_cache[tracking["request"]] = (operation, reply)
                self.active = None
                self.stopping = None
                replies.append(reply)
            elif self.clock() - tracking["started"] > p["timeout"]:
                self.disarmed = True
                self.active = None
                self.stopping = None
                reply = self.output("error", tracking["request"], "Failed", "Physical feedback deadline exceeded; STOP/release unresolved, use independent lab stop")
                self.request_cache[tracking["request"]] = ("stop" if "target" in tracking else "move", reply)
                replies.append(reply)
        replies.append(self.output("state", message=self.profile_error or ("Operator controls disarmed" if self.disarmed else "Fresh physical joint readback")))
        return replies

    def current_hold_verified(self, require_advance=False):
        hold = self.verified_hold
        if not hold or not self.stop_verified or self.clock() - hold["verified"] > self.profile["freshness"]:
            return False
        s = self.samples.get(self.profile["joint"])
        valid = bool(s and self.fresh(s) and (s.source_time > hold["stamp"] if require_advance else s.source_time >= hold["stamp"]) and s.compliant is False and
            s.goal is not None and abs(s.goal - hold["target"]) <= self.profile["stop_tolerance"] and
            abs(s.position - hold["target"]) <= self.profile["stop_tolerance"])
        if valid and s.source_time > hold["stamp"]:
            hold.update(verified=self.clock(), stamp=s.source_time)
        return valid


def emit(replies):
    for reply in replies:
        print(json.dumps(reply, separators=(",", ":"), allow_nan=False), flush=True)


def main(bridge_factory=None, input_stream=None):
    from reachy_trainer import ReachyTrainerBridge
    bridge = (bridge_factory or ReachyTrainerBridge)(network_sink=emit)
    input_stream = input_stream or sys.stdin
    inbox = queue.PriorityQueue()
    serial = 0

    def reader():
        nonlocal serial
        while True:
            line = input_stream.readline(65537)
            if not line:
                bridge.stop_pending.set()
                serial += 1
                inbox.put((0, serial, None))
                return
            try:
                if len(line) > 65536 or not line.endswith("\n"):
                    raise ValueError()
                msg = json.loads(line, parse_constant=lambda _: (_ for _ in ()).throw(ValueError()))
                if isinstance(msg, dict) and msg.get('op') == 'network_update':
                    plan = msg.get('network')
                    generation = msg.get('generation')
                    if (msg.get('protocol') == PROTOCOL and isinstance(generation, str) and
                            re.fullmatch(r'[a-fA-F0-9]{32}', generation) and isinstance(plan, dict) and
                            plan.get('ethernet_first') is True and isinstance(plan.get('interfaces'), list)):
                        bridge.network_update = (generation, plan)
                    continue
                if isinstance(msg,dict) and msg.get('op')=='stop':bridge.notice_stop(msg)
                stop = isinstance(msg, dict) and msg.get("op") == "stop" and msg.get("generation") == bridge.generation
                if stop:
                    bridge.stop_pending.set()
                serial += 1
                inbox.put((0 if stop else 1, serial, msg))
            except Exception:
                serial += 1
                inbox.put((1, serial, {}))

    threading.Thread(target=reader, daemon=True).start()
    while not bridge.released:
        try:
            _, _, msg = inbox.get(timeout=0.1)
        except queue.Empty:
            gesture = getattr(bridge, 'speech_gesture', None)
            if bridge.client and (bridge.active or bridge.stopping or gesture and
                    (gesture['returning'] or gesture['ending'] or bridge.clock()>=gesture['lease'])):
                emit(bridge.process({"protocol": 1, "generation": bridge.generation, "op": "poll"}))
            continue
        if msg is None:
            if bridge.ever_commanded and not bridge.stop_verified:
                # Parent disappearance is a fault. Attempt one reviewed hold, never
                # a motion retry or a compliance change; no release success follows.
                emit(bridge.process({"protocol": 1, "generation": bridge.generation, "op": "stop", "request": "eof-stop"}))
                emit([bridge.output("error", result="Failed", message="Host channel closed while physical release requires verification")])
                return 2
            if bridge.client:
                bridge.client.close()
            return 0
        emit(bridge.process(msg))
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
