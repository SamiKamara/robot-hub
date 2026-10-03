"""Offline control-boundary and actual-protobuf SDK doubles. Never contact a robot."""
import copy
import io
import json
import math
import queue
import subprocess
import sys
import threading
import unittest
from unittest.mock import patch

import spot_bridge as bridge


def reviewed_profile():
    # Synthetic test values only, never an example physical profile.
    return {"expected_version": bridge.SDK_VERSION, "expected_serial": "SYNTHETIC-SERIAL",
            "sdk_version": bridge.SDK_VERSION, "joint": "body_pitch", "units": "rad",
            "preset": "synthetic-pitch", "minimum": -0.2, "maximum": 0.2, "target": 0.02,
            "rate": 0.01, "maximum_delta": 0.03, "timeout": 6.0, "freshness": 0.5,
            "tolerance": 0.005, "reviewed": True, "identity_reviewed": True,
            "stop_reviewed": True, "estop_verified": True, "estop_config_id": "synthetic-config",
            "estop_endpoint_id": "synthetic-independent-estop", "stop_mode": "safe_power_off",
            "stop_velocity_tolerance": 0.001, "stop_samples": 2}


class FakeSDK:
    def __init__(self):
        self.calls = []
        self.alive = False
        self.held = False
        self.fail_auth = self.fail_acquire = self.fail_keepalive = self.fail_stop = self.fail_release = False
        self.fail_sample = False
        self.acquire_unknown = False
        self.same_stamp = False
        self.command_complete = False
        self.stop_complete = False
        self.feedback_age = 0.01
        self.feedback_failed = False
        self.data = {"instance": "SYNTHETIC-SERIAL", "version": bridge.SDK_VERSION,
                     "position": 0.0, "age_seconds": 0.01, "stamp": 1.0, "velocity": 0.0,
                     "powered": True, "power_off": False, "faulted": False, "time_sync": True,
                     "estop_none": True, "estop_config_id": "synthetic-config",
                     "estop_endpoints": [{"id": "synthetic-independent-estop", "level_none": True,
                                          "age": 0.01, "timeout": 2.0}]}

    def connect(self, host, username, password):
        self.calls.append("connect")
        if self.fail_auth:
            print("synthetic-password secret exception output")
            raise RuntimeError("synthetic-password should never be logged")

    def sample(self):
        self.calls.append("sample")
        if self.fail_sample:
            raise ConnectionError("synthetic-password network error")
        if not self.same_stamp:
            self.data["stamp"] += 1.0
        return copy.deepcopy(self.data)

    def acquire(self):
        self.calls.append("acquire")
        if self.fail_acquire:
            raise RuntimeError("tablet owns lease")
        self.held = True
        if self.fail_keepalive:
            raise RuntimeError("keepalive initialization failed")
        self.alive = True

    def owns_control(self):
        return self.held

    def acquisition_refused(self):
        return self.fail_acquire and not self.acquire_unknown and not self.held

    def control_alive(self):
        return self.alive

    def stand(self):
        self.calls.append("stand")
        return 11

    def pose(self, sample, profile):
        self.calls.append("pose")
        return 12

    def safe_stop(self):
        self.calls.append("safe_stop")
        if self.fail_stop:
            raise ConnectionError("ambiguous dispatch")
        return 13

    def feedback(self, command_id, stopping=False):
        self.calls.append("feedback")
        return {"complete": self.stop_complete if stopping else self.command_complete,
                "failed": self.feedback_failed, "age_seconds": self.feedback_age}

    def release(self):
        self.calls.append("release")
        if self.fail_release:
            raise ConnectionError("return not acknowledged")
        self.held = self.alive = False

    def close(self):
        self.calls.append("close")
        if self.held:
            raise bridge.BridgeError("owned")

    def abandon_parent(self):
        self.calls.append("abandon_parent")
        self.alive = False


class BridgeChecks(unittest.TestCase):
    def setUp(self):
        self.sdk = FakeSDK()
        self.now = 1.0
        self.bridge = bridge.SpotBridge(lambda: self.sdk, lambda: self.now)

    def send(self, op, **kw):
        return self.bridge.handle(dict(protocol=1, op=op, generation="a" * 32, **kw))

    def connect(self, profile=None):
        return self.send("connect", robot="spot", application="exercise-trainer", instance="spot-lab",
                         host="synthetic.invalid", username="synthetic-user", password="synthetic-password",
                         profile=profile or {})

    def ready(self):
        self.connect(reviewed_profile())
        self.send("acquire", request="acquire")
        self.assertTrue(self.bridge.owned)

    def safed(self):
        self.send("stop", request="stop")
        self.sdk.stop_complete = True
        self.sdk.data.update(powered=False, power_off=True)
        self.send("poll")
        self.send("poll")
        self.assertTrue(self.bridge.stop_verified)

    def test_readonly_connect_does_not_control_and_reports_discovered_serial(self):
        result = self.connect()[0]
        self.assertEqual(self.sdk.calls, ["connect", "sample"])
        self.assertEqual(result["instance"], "spot-lab")
        self.assertIn("SYNTHETIC-SERIAL", result["summary"])
        self.assertFalse(result["control_ready"])
        self.assertEqual(self.send("move", request="m", preset="stand")[0]["result"], "Rejected")
        self.assertEqual(self.send("stop", request="s")[0]["result"], "ReadOnlyClosed")
        self.assertEqual(self.send("release", request="r")[0]["kind"], "released")
        self.assertNotIn("safe_stop", self.sdk.calls)

    def test_missing_invalid_version_or_limits_keep_connect_readonly(self):
        for key, value in (("rate", 0), ("maximum", math.nan), ("maximum_delta", 0),
                           ("expected_version", "old-release"), ("expected_serial", ""),
                           ("identity_reviewed", False), ("stop_samples", 1), ("stop_mode", "freeze")):
            with self.subTest(key=key):
                self.setUp()
                p = reviewed_profile()
                p[key] = value
                events = self.connect(p)
                self.assertEqual(events[0]["kind"], "state")
                self.assertFalse(events[0]["capability"])
                self.assertEqual(self.send("acquire", request="a")[0]["result"], "Rejected")
                self.assertNotIn("acquire", self.sdk.calls)

    def test_nullable_unity_dto_and_unknown_fields(self):
        self.connect()
        event = self.send("poll", request=None, preset="", robot="", application=None,
                          instance=None, host="", username=None, password=None, profile=None)[0]
        self.assertEqual(event["kind"], "state")
        self.assertEqual(self.send("poll", arbitrary_coordinates=[1, 2])[0]["result"], "Rejected")

    def test_stale_generation_and_cross_application_refuse(self):
        self.connect()
        event = self.bridge.handle({"op": "acquire", "generation": "old", "request": "x"})[0]
        self.assertEqual(event["result"], "Rejected")
        self.assertNotIn("acquire", self.sdk.calls)
        self.setUp()
        event = self.send("connect", robot="reachy", application="personal-trainer", instance="label",
                          host="synthetic.invalid", username="x", password="y")[0]
        self.assertEqual(event["result"], "Rejected")

    def test_auth_failure_sanitized_and_partial_start_closes(self):
        self.sdk.fail_auth = True
        input_line = json.dumps(dict(protocol=1, op="connect", generation="a" * 32, robot="spot", application="exercise-trainer",
                                    instance="label", host="synthetic.invalid", username="u", password="synthetic-password"))
        output, errors = io.StringIO(), io.StringIO()
        with patch("sys.stderr", errors):
            bridge.run(io.StringIO(input_line + "\n"), output, self.bridge)
        self.assertNotIn("synthetic-password", output.getvalue() + errors.getvalue())
        self.assertIn("close", self.sdk.calls)
        self.assertFalse(self.bridge.owned)

    def test_independent_estop_and_firmware_gate_acquire(self):
        for key, value in (("instance", "changed-serial"), ("version", "4.1.1"),
                           ("estop_config_id", "changed-config"), ("estop_none", False),
                           ("estop_endpoints", []), ("time_sync", False), ("age_seconds", 2.0)):
            with self.subTest(key=key):
                self.setUp()
                self.connect(reviewed_profile())
                self.sdk.data[key] = value
                self.assertEqual(self.send("acquire", request="a")[0]["result"], "Rejected")
                self.assertNotIn("acquire", self.sdk.calls)
        for key, value in (("id", "wrong-endpoint"), ("age", 3.0), ("level_none", False)):
            self.setUp()
            self.connect(reviewed_profile())
            self.sdk.data["estop_endpoints"][0][key] = value
            self.assertEqual(self.send("acquire", request="a")[0]["result"], "Rejected")

    def test_acquire_refuses_existing_owner_without_takeover(self):
        self.connect(reviewed_profile())
        self.sdk.fail_acquire = True
        self.assertEqual(self.send("acquire", request="a")[0]["kind"], "error")
        self.assertFalse(self.bridge.owned)
        self.assertEqual(self.send("stop", request="stop")[0]["result"], "ControlNotAcquired")
        self.assertEqual(self.send("release", request="r")[0]["kind"], "released")

    def test_ambiguous_acquire_keeps_possible_ownership(self):
        self.connect(reviewed_profile())
        self.sdk.fail_acquire = self.sdk.acquire_unknown = True
        self.assertEqual(self.send("acquire", request="a")[0]["kind"], "error")
        self.assertTrue(self.bridge.owned)
        self.assertEqual(self.send("release", request="r")[0]["result"], "Rejected")

    def test_partial_acquire_keeps_owned_and_unresolved(self):
        self.connect(reviewed_profile())
        self.sdk.fail_keepalive = True
        self.send("acquire", request="a")
        self.assertTrue(self.bridge.owned)
        self.assertEqual(self.send("release", request="r")[0]["result"], "Rejected")
        self.assertNotIn("close", self.sdk.calls)

    def test_motors_off_acquire_waits_for_external_power_without_power_command(self):
        self.sdk.data.update(powered=False, power_off=True)
        self.connect(reviewed_profile())
        events = self.send("acquire", request="a")
        self.assertTrue(events[-1]["control_owned"])
        self.assertFalse(events[-1]["control_ready"])
        self.assertFalse(self.bridge.faulted)
        self.assertFalse(self.send("poll")[0]["control_ready"])
        self.assertFalse(self.bridge.faulted)
        self.sdk.data.update(powered=True, power_off=False)
        self.assertTrue(self.send("poll")[0]["control_ready"])
        self.assertNotIn("stand", self.sdk.calls)
        self.assertNotIn("pose", self.sdk.calls)

    def test_stand_and_pose_require_measured_feedback(self):
        self.ready()
        self.assertEqual(self.send("move", request="stand", preset="stand")[0]["result"], "Accepted")
        self.assertTrue(self.send("poll")[0]["control_ready"])
        self.assertEqual(self.send("poll")[-1]["result"], "Running")
        self.sdk.command_complete = True
        self.assertEqual(self.send("poll")[-1]["result"], "Completed")
        self.assertEqual(self.send("move", request="pose", preset="synthetic-pitch")[0]["result"], "Accepted")
        self.assertEqual(self.send("poll")[-1]["result"], "Running")
        self.sdk.data["position"] = 0.02
        self.assertEqual(self.send("poll")[-1]["result"], "Completed")
        self.assertEqual(self.send("move", request="pose", preset="synthetic-pitch")[0]["result"], "Rejected")

    def test_unknown_preset_and_excess_delta_refuse_before_rpc(self):
        self.ready()
        self.assertEqual(self.send("move", request="m", preset="walk")[0]["result"], "Rejected")
        self.sdk.data["position"] = -0.1
        self.assertEqual(self.send("move", request="m", preset="synthetic-pitch")[0]["result"], "Rejected")
        self.assertEqual(self.send("move", request="s", preset="stand")[0]["result"], "Rejected")
        self.assertNotIn("stand", self.sdk.calls)
        self.assertNotIn("pose", self.sdk.calls)

    def test_timeout_fault_does_not_resume_and_release_stays_blocked(self):
        self.ready()
        self.send("move", request="m", preset="synthetic-pitch")
        self.now += 7
        self.assertEqual(self.send("poll")[-1]["result"], "Failed")
        self.assertEqual(self.send("move", request="m2", preset="synthetic-pitch")[0]["result"], "Rejected")
        self.assertEqual(self.send("release", request="r")[0]["result"], "Rejected")

    def test_feedback_delay_is_included_in_emitted_telemetry_age(self):
        self.ready()
        self.send("move", request="m", preset="synthetic-pitch")
        self.sdk.command_complete = True
        self.sdk.data["position"] = 0.02
        original_feedback = self.sdk.feedback
        def delayed_feedback(*args, **kw):
            self.now += 1.0
            return original_feedback(*args, **kw)
        self.sdk.feedback = delayed_feedback
        events = self.send("poll")
        self.assertGreater(events[0]["age_seconds"], 1.0)
        self.assertFalse(events[0]["control_ready"])
        self.assertEqual(events[-1]["result"], "Failed")

    def test_lease_or_identity_loss_latches_fault_without_fake_stop(self):
        for change in ("lease", "serial", "estop"):
            self.setUp()
            self.ready()
            self.send("move", request="m", preset="synthetic-pitch")
            if change == "lease":
                self.sdk.alive = False
            elif change == "serial":
                self.sdk.data["instance"] = "different"
            else:
                self.sdk.data["estop_config_id"] = "different"
            events = self.send("poll")
            self.assertFalse(events[0]["control_ready"])
            self.assertEqual(events[-1]["result"], "Failed")
            self.assertFalse(self.bridge.stop_verified)
            self.sdk.alive = True
            self.sdk.data.update(instance="SYNTHETIC-SERIAL", estop_config_id="synthetic-config")
            self.assertEqual(self.send("move", request="new", preset="stand")[0]["result"], "Rejected")

    def test_accepted_stop_is_not_verified_and_duplicate_stop_is_not_sent(self):
        self.ready()
        self.send("move", request="m", preset="synthetic-pitch")
        self.assertEqual(self.send("stop", request="stop")[0]["result"], "Accepted")
        self.assertIsNone(self.bridge.active)
        self.assertEqual(self.send("stop", request="stop")[-1]["result"], "Running")
        self.assertEqual(self.sdk.calls.count("safe_stop"), 1)
        self.assertEqual(self.send("release", request="r")[0]["result"], "Rejected")

    def test_sdk_stop_feedback_and_distinct_fresh_motoroff_samples_required(self):
        self.ready()
        self.send("stop", request="stop")
        self.sdk.stop_complete = True
        self.sdk.data.update(powered=False, power_off=True)
        self.sdk.same_stamp = True
        for _ in range(4):
            self.send("poll")
        self.assertFalse(self.bridge.stop_verified)
        self.sdk.same_stamp = False
        self.assertEqual(self.send("poll")[-1]["result"], "Running")
        self.assertEqual(self.send("poll")[-1]["result"], "StopVerified")
        self.assertEqual(self.send("release", request="release")[0]["kind"], "released")
        self.assertEqual(self.sdk.calls[-2:], ["release", "close"])

    def test_stale_feedback_motor_on_high_velocity_and_timeouts_never_verify(self):
        for fault in ("feedback", "motor", "velocity", "telemetry"):
            self.setUp()
            self.ready()
            self.send("stop", request="stop")
            self.sdk.stop_complete = True
            self.sdk.data.update(powered=False, power_off=True)
            if fault == "feedback": self.sdk.feedback_age = 2.0
            if fault == "motor": self.sdk.data["power_off"] = False
            if fault == "velocity": self.sdk.data["velocity"] = 0.1
            if fault == "telemetry": self.sdk.data["age_seconds"] = 2.0
            self.send("poll")
            self.send("poll")
            self.assertFalse(self.bridge.stop_verified)
            self.now += 7.0
            self.assertEqual(self.send("poll")[-1]["result"], "Failed")
            self.assertEqual(self.send("release", request="r")[0]["result"], "Rejected")

    def test_ambiguous_stop_and_release_failure_retain_session(self):
        self.ready()
        self.sdk.fail_stop = True
        self.assertEqual(self.send("stop", request="stop")[0]["kind"], "error")
        self.sdk.fail_stop = False
        self.assertEqual(self.send("stop", request="stop")[0]["result"], "Rejected")
        self.assertEqual(self.sdk.calls.count("safe_stop"), 1)
        self.assertIsNotNone(self.bridge.sdk)

    def test_stop_replay_and_release_recheck_motor_identity_time_sync(self):
        for key, value in (("powered", True), ("instance", "other-serial"), ("time_sync", False),
                           ("age_seconds", 2.0), ("velocity", 0.1)):
            for op in ("stop", "release"):
                with self.subTest(key=key, op=op):
                    self.setUp()
                    self.ready()
                    self.safed()
                    self.sdk.data[key] = value
                    self.send(op, request="stop" if op == "stop" else "release")
                    self.assertFalse(self.bridge.stop_verified)
                    self.assertIsNotNone(self.bridge.sdk)
                    self.assertNotIn("release", self.sdk.calls)
        self.setUp()
        self.ready()
        self.safed()
        self.sdk.fail_release = True
        self.assertEqual(self.send("release", request="r")[0]["kind"], "error")
        self.assertTrue(self.bridge.owned)
        self.assertIsNotNone(self.bridge.sdk)

    def test_connection_loss_and_parent_eof_do_not_auto_return_control(self):
        self.ready()
        self.sdk.fail_sample = True
        self.assertEqual(self.send("poll")[0]["kind"], "error")
        self.assertFalse(self.bridge.stop_verified)
        self.bridge.parent_closed()
        self.assertIn("abandon_parent", self.sdk.calls)
        self.assertNotIn("release", self.sdk.calls)
        self.assertNotIn("close", self.sdk.calls)

    def test_nonfinite_json_and_oversize_lines_sanitized(self):
        output = io.StringIO()
        bridge.run(io.StringIO('{"op":"connect","secret":"never-echo", "x":NaN}\n' + 'x' * 40000 + '\n'), output, self.bridge)
        self.assertNotIn("never-echo", output.getvalue())
        self.assertEqual(len(output.getvalue().splitlines()), 2)
        self.assertTrue(all(json.loads(l)["result"] == "Rejected" for l in output.getvalue().splitlines()))

    def test_failed_readonly_startup_remains_cleanable(self):
        base = dict(protocol=1, op="connect", generation="a" * 32, robot="spot", application="exercise-trainer",
                    instance="spot-lab", host="synthetic.invalid", username="synthetic-user", password="synthetic-password")
        for failure in ("credentials", "endpoint", "auth", "import"):
            with self.subTest(failure=failure):
                self.setUp()
                msg = dict(base)
                if failure == "credentials": msg["password"] = ""
                if failure == "endpoint": msg["host"] = "https://forbidden.invalid"
                if failure == "auth": self.sdk.fail_auth = True
                if failure == "import":
                    self.sdk.connect = lambda *_: (_ for _ in ()).throw(ModuleNotFoundError("no SDK"))
                output = io.StringIO()
                lines = [msg, {"protocol": 1, "op": "stop", "generation": "a" * 32, "request": "stop"},
                         {"protocol": 1, "op": "release", "generation": "a" * 32, "request": "release"}]
                bridge.run(io.StringIO("\n".join(json.dumps(m) for m in lines) + "\n"), output, self.bridge)
                events = [json.loads(l) for l in output.getvalue().splitlines()]
                self.assertEqual(events[0]["generation"], "a" * 32)
                self.assertIn("ReadOnlyClosed", [e.get("result") for e in events])
                self.assertEqual(events[-1]["kind"], "released")
                self.assertIsNone(self.bridge.sdk)

    def test_subprocess_release_ack_exits_without_parent_eof(self):
        # Invalid host refuses before SDK imports or network; exercises real pipes.
        process = subprocess.Popen([sys.executable, "-u", bridge.__file__], stdin=subprocess.PIPE,
                                   stdout=subprocess.PIPE, stderr=subprocess.PIPE, text=True)
        try:
            connect = dict(protocol=1, op="connect", generation="a" * 32, robot="spot", application="exercise-trainer",
                           instance="spot-lab", host="invalid host", username="u", password="synthetic-password")
            for msg in (connect, {"protocol": 1, "op": "stop", "generation": "a" * 32, "request": "s"},
                        {"protocol": 1, "op": "release", "generation": "a" * 32, "request": "r"}):
                process.stdin.write(json.dumps(msg) + "\n")
                process.stdin.flush()
                event = json.loads(process.stdout.readline())
                self.assertEqual(event["generation"], "a" * 32)
            self.assertEqual(event["kind"], "released")
            self.assertEqual(process.wait(timeout=3), 0)
            self.assertNotIn("synthetic-password", process.stderr.read())
        finally:
            if process.poll() is None: process.kill()
            process.stdin.close()
            process.stdout.close()
            process.stderr.close()

    def test_priority_stop_bypasses_pending_move_and_aborts_extra_read_rpcs(self):
        class QueueInput:
            def __init__(self): self.lines = queue.Queue()
            def readline(self, *_): return self.lines.get(timeout=3)
        self.ready()
        input_stream, output = QueueInput(), io.StringIO()
        entered = threading.Event()
        original_sample = self.sdk.sample
        def blocked_sample():
            self.sdk.sample = original_sample
            entered.set()
            if not self.bridge.incoming_stop.wait(timeout=2):
                raise RuntimeError("priority stop was not admitted")
            raise bridge.PollInterrupted()
        self.sdk.sample = blocked_sample
        worker = threading.Thread(target=bridge.run, args=(input_stream, output, self.bridge), daemon=True)
        worker.start()
        input_stream.lines.put(json.dumps({"protocol": 1, "op": "poll", "generation": "a" * 32}) + "\n")
        self.assertTrue(entered.wait(timeout=2))
        input_stream.lines.put(json.dumps({"protocol": 1, "op": "move", "generation": "a" * 32,
                                          "request": "late-move", "preset": "stand"}) + "\n")
        input_stream.lines.put(json.dumps({"protocol": 1, "op": "stop", "generation": "a" * 32, "request": "stop"}) + "\n")
        input_stream.lines.put("")
        worker.join(timeout=3)
        self.assertFalse(worker.is_alive())
        self.assertIn("safe_stop", self.sdk.calls)
        self.assertNotIn("stand", self.sdk.calls)
        events = [json.loads(l) for l in output.getvalue().splitlines()]
        self.assertEqual(events[0]["request"], "stop")
        self.assertEqual(events[0]["result"], "Accepted")
        self.assertEqual(events[-1]["result"], "Rejected")


try:
    from bosdyn.api import basic_command_pb2, robot_command_pb2, trajectory_pb2
    from bosdyn.api.spot import robot_command_pb2 as spot_command_pb2
    from bosdyn.client.math_helpers import Quat, SE3Pose
    HAS_SDK = True
except ImportError:
    HAS_SDK = False


@unittest.skipUnless(HAS_SDK, "Install pinned requirements for the real-protobuf SDK-double checks.")
class ActualSDKDoubleChecks(unittest.TestCase):
    def test_actual_sample_maps_fresh_identity_state_and_independent_estop(self):
        from types import SimpleNamespace
        from unittest.mock import Mock
        from bosdyn.api import estop_pb2, robot_id_pb2, robot_state_pb2
        from bosdyn.client import frame_helpers
        adapter = bridge.SpotSDK()
        adapter.robot = Mock()
        adapter.robot.time_sec.return_value = 10.02
        adapter.robot.time_sync.endpoint.has_established_time_sync = True
        ident = robot_id_pb2.RobotId(serial_number="SYNTHETIC-SERIAL")
        ident.software_release.version.major_version = 5
        ident.software_release.version.minor_version = 2
        state = robot_state_pb2.RobotState()
        state.kinematic_state.acquisition_timestamp.seconds = 10
        state.kinematic_state.velocity_of_body_in_odom.SetInParent()
        state.power_state.motor_power_state = robot_state_pb2.PowerState.STATE_ON
        config = estop_pb2.EstopConfig(unique_id="synthetic-config")
        estop = estop_pb2.EstopSystemStatus(stop_level=estop_pb2.ESTOP_LEVEL_NONE)
        ep = estop.endpoints.add(stop_level=estop_pb2.ESTOP_LEVEL_NONE)
        ep.endpoint.unique_id = "synthetic-independent-estop"
        ep.endpoint.timeout.seconds = 2
        ep.time_since_valid_response.nanos = 10_000_000
        adapter.id_client = Mock(get_id=Mock(return_value=ident))
        adapter.state_client = Mock(get_robot_state=Mock(return_value=state))
        adapter.estop_client = Mock(get_config=Mock(return_value=config), get_status=Mock(return_value=estop))
        with patch.object(frame_helpers, "get_a_tform_b", return_value=SE3Pose(0.1, 0.2, 0.3, Quat.from_pitch(0.02))):
            sample = adapter.sample()
        self.assertEqual(sample["instance"], "SYNTHETIC-SERIAL")
        self.assertEqual(sample["version"], "5.2.0")
        self.assertAlmostEqual(sample["position"], 0.02)
        self.assertAlmostEqual(sample["age_seconds"], 0.02)
        self.assertTrue(sample["time_sync"] and sample["powered"] and sample["estop_none"])
        self.assertFalse(sample["power_off"])
        self.assertEqual(sample["estop_endpoints"][0]["id"], "synthetic-independent-estop")
        state.kinematic_state.ClearField("velocity_of_body_in_odom")
        with self.assertRaises(bridge.BridgeError):
            adapter.sample()

    def test_actual_nonforce_acquire_failure_callback_and_confirmed_release(self):
        from unittest.mock import Mock
        from bosdyn.client import lease
        adapter = bridge.SpotSDK()
        adapter.lease_client = Mock()
        owned = object()
        adapter.lease_client.acquire.return_value = owned
        adapter.robot = Mock()
        adapter.robot.lease_wallet.get_lease.return_value = owned
        keepalive = Mock(is_alive=Mock(return_value=True))
        with patch.object(lease, "LeaseKeepAlive", return_value=keepalive) as factory:
            adapter.acquire()
        adapter.lease_client.acquire.assert_called_once_with(timeout=bridge.RPC_TIMEOUT)
        adapter.lease_client.take.assert_not_called()
        self.assertFalse(factory.call_args.kwargs["return_at_exit"])
        self.assertFalse(factory.call_args.kwargs["warnings"])
        self.assertTrue(adapter.control_alive())
        factory.call_args.kwargs["on_failure_callback"](RuntimeError("synthetic failure"))
        self.assertFalse(adapter.control_alive())
        adapter.lease_client.return_lease.side_effect = ConnectionError("unacknowledged")
        with self.assertRaises(ConnectionError): adapter.release()
        keepalive.shutdown.assert_not_called()
        self.assertTrue(adapter.owns_control())
        adapter.lease_client.return_lease.side_effect = None
        adapter.release()
        keepalive.shutdown.assert_called_once()
        self.assertFalse(adapter.owns_control())

    def test_priority_stop_blocks_the_next_read_rpc(self):
        from unittest.mock import Mock
        adapter = bridge.SpotSDK()
        adapter.id_client = Mock()
        adapter.state_client = Mock()
        def identity(*_, **__):
            adapter.stop_requested.set()
            return object()
        adapter.id_client.get_id.side_effect = identity
        with self.assertRaises(bridge.PollInterrupted):
            adapter.sample()
        adapter.id_client.get_id.assert_called_once()
        adapter.state_client.get_robot_state.assert_not_called()

    def test_authentication_only_connect_and_cleanup_call_surface(self):
        from types import SimpleNamespace
        from unittest.mock import Mock, MagicMock
        import bosdyn.client
        robot = MagicMock()
        robot.time_sync = SimpleNamespace(wait_for_sync=Mock())
        sdk = Mock()
        sdk.create_robot.return_value = robot
        adapter = bridge.SpotSDK()
        with patch.object(bosdyn.client, "create_standard_sdk", return_value=sdk):
            adapter.connect("synthetic.invalid", "test-user", "test-password")
        self.assertEqual(robot.authenticate.call_count, 1)
        self.assertEqual(robot.ensure_client.call_count, 5)
        robot.power_on.assert_not_called()
        robot.power_off.assert_not_called()
        adapter.close()
        robot.__exit__.assert_called_once_with(None, None, None)
        robot.shutdown.assert_called_once()

    def test_actual_body_trajectory_preserves_measured_translation_and_bounds_rate(self):
        from unittest.mock import Mock
        adapter = bridge.SpotSDK()
        adapter.command_client = Mock()
        p = bridge.Profile.parse(reviewed_profile())
        measured = SE3Pose(0.42, -0.33, 0.51, Quat.from_yaw(0.3))
        adapter.pose({"pose": measured}, p)
        command = adapter.command_client.robot_command.call_args.args[0]
        params = spot_command_pb2.MobilityParams()
        command.synchronized_command.mobility_command.params.Unpack(params)
        body = params.body_control.body_pose
        self.assertEqual(body.root_frame_name, "odom")
        trajectory = body.base_offset_rt_root
        self.assertEqual(len(trajectory.points), 2)
        self.assertEqual(trajectory.ang_interpolation, trajectory_pb2.ANG_INTERP_LINEAR)
        end = trajectory.points[-1]
        self.assertEqual((end.pose.position.x, end.pose.position.y, end.pose.position.z), (0.42, -0.33, 0.51))
        self.assertAlmostEqual(bridge.seconds(end.time_since_reference), 2.0)
        from bosdyn import geometry
        self.assertAlmostEqual(geometry.to_euler_zxy(end.pose.rotation).pitch, p.target)

    def test_actual_safe_stop_is_safe_power_off_and_feedback_is_measured(self):
        from unittest.mock import Mock
        adapter = bridge.SpotSDK()
        adapter.command_client = Mock()
        adapter.safe_stop()
        command = adapter.command_client.robot_command.call_args.args[0]
        self.assertTrue(command.full_body_command.HasField("safe_power_off_request"))
        self.assertFalse(command.full_body_command.HasField("freeze_request"))
        reply = robot_command_pb2.RobotCommandFeedbackResponse()
        reply.header.response_timestamp.seconds = 20
        reply.feedback.full_body_feedback.status = basic_command_pb2.RobotCommandFeedbackStatus.STATUS_PROCESSING
        reply.feedback.full_body_feedback.safe_power_off_feedback.status = basic_command_pb2.SafePowerOffCommand.Feedback.STATUS_POWERED_OFF
        adapter.command_client.robot_command_feedback.return_value = reply
        adapter.robot = Mock()
        adapter.robot.time_sec.return_value = 20.01
        result = adapter.feedback(13, stopping=True)
        self.assertTrue(result["complete"])
        self.assertFalse(result["failed"])
        self.assertAlmostEqual(result["age_seconds"], 0.01)


if __name__ == "__main__":
    unittest.main()
