"""Executable offline safety tests and actual pinned-SDK loopback tests.

python bridges/reachy_tests.py                  # standard-library transport doubles
<Reachy runtime> bridges/reachy_tests.py --sdk   # additionally actual gRPC/protobuf
No test addresses, credentials or physical robots are used.
"""
import copy
import json
import subprocess
import sys
import time
import unittest
from pathlib import Path

from reachy_bridge import ReachyBridge, ReachyRpcClient, Sample, fingerprint


class Clock:
    now = 1000.0
    def __call__(self):
        return self.now
    def advance(self, step=0.11):
        self.now += step


class FakeClient:
    def __init__(self, endpoint, clock):
        self.clock = clock
        self.commands = []
        self.names = {"r_elbow_pitch": 7}
        self.position = 0.0
        self.goal = 0.0
        self.compliant = False
        self.stamp = None
        self.closed = False
        self.fail_read = False
        self.fail_command = False
        self.generation = 2023
    def discover(self):
        return self.names, "reachy1-generation-" + str(self.generation)
    def read(self):
        if self.fail_read:
            raise OSError("sensitive remote diagnostic MUST_NOT_LEAK")
        return {"r_elbow_pitch": Sample(self.position, self.compliant,
            self.stamp if self.stamp is not None else self.clock.now,
            self.clock.now, self.goal)}
    def command(self, joint, position, rate):
        self.commands.append((joint, position, rate))
        if self.fail_command:
            raise TimeoutError("sensitive command timeout MUST_NOT_LEAK")
        self.goal = position
    def close(self):
        self.closed = True


def valid_profile():
    # Synthetic test fixture only; never install this as a physical motion profile.
    return {"reviewed": True, "stop_reviewed": True, "identity_reviewed": True,
        "expected_version": "reachy1-generation-2023",
        "expected_joint_fingerprint": fingerprint({"r_elbow_pitch": 7}),
        "joint": "r_elbow_pitch", "units": "rad", "preset": "synthetic-test",
        "minimum": -0.2, "maximum": 0.2, "target": 0.05, "rate": 0.02,
        "timeout": 2.0, "freshness": 0.5, "tolerance": 0.001,
        "stop_tolerance": 0.001, "maximum_delta": 0.1, "stop_interval": 0.1, "stop_samples": 3}


class SafetyTests(unittest.TestCase):
    def setUp(self):
        self.clock = Clock()
        self.client = FakeClient("ignored", self.clock)
        self.bridge = ReachyBridge(lambda _: self.client, clock=self.clock, wall=self.clock)
    def connect(self, profile=None):
        return self.bridge.process({"protocol": 1, "generation": "44444444444444444444444444444444", "op": "connect",
            "robot": "reachy", "application": "personal-trainer", "instance": "synthetic-only",
            "host": "loopback-only:1", "profile": valid_profile() if profile is None else profile})[0]
    def op(self, op, request="test", **fields):
        return self.bridge.process({"protocol": 1, "generation": "44444444444444444444444444444444", "op": op,
            "request": request, **fields})
    def move(self, request="move"):
        return self.op("move", request, preset="synthetic-test")[0]
    def polls(self, count=3):
        replies = []
        for _ in range(count):
            self.clock.advance()
            replies += self.op("poll")
        return replies
    def test_connect_reads_without_writing(self):
        state = self.connect()
        self.assertTrue(state["control_ready"])
        self.assertEqual(self.client.commands, [])
    def test_stop_uses_its_own_tolerance_not_completion_tolerance(self):
        p=valid_profile();p['tolerance']=.02;p['stop_tolerance']=.001
        self.connect(p);self.move();self.client.position=.04;self.polls()
        self.op('stop','stop');self.client.position=.045;self.polls()
        self.assertFalse(self.bridge.stop_verified)
        self.client.position=.04;self.polls()
        self.assertTrue(self.bridge.stop_verified)
    def test_empty_profile_connects_read_only(self):
        self.assertFalse(self.connect({})["control_ready"])
        self.assertEqual(self.move()["result"], "Rejected")
        self.assertFalse(self.client.commands)
    def test_review_checks_each_field(self):
        for key in ("reviewed", "stop_reviewed", "identity_reviewed"):
            self.setUp()
            p = valid_profile(); p[key] = False
            self.assertFalse(self.connect(p)["control_ready"], key)
            self.assertEqual(self.move()["result"], "Rejected")
    def test_malformed_limits_and_nonnumeric_fields_fail_closed(self):
        for key, value in (("minimum", 0.3), ("target", 3), ("rate", 0),
            ("rate", True), ("target", float("nan")), ("maximum_delta", 3),
            ("stop_samples", 2), ("tolerance", 0.09), ("timeout", 100),
            ("stop_interval", 0), ("freshness", 100), ("units", "degrees")):
            self.setUp()
            p = valid_profile(); p[key] = value
            self.assertFalse(self.connect(p)["control_ready"], key)
            self.assertEqual(self.move()["result"], "Rejected", key)
            self.assertFalse(self.client.commands)
    def test_changed_generation_and_joint_identity_cannot_arm(self):
        for key, value in (("expected_version", "reachy1-generation-2021"),
            ("expected_joint_fingerprint", "0" * 64), ("joint", "l_elbow_pitch")):
            self.setUp(); p = valid_profile(); p[key] = value
            self.assertFalse(self.connect(p)["control_ready"])
    def test_absent_stale_future_sensor_timestamp_blocks_motion(self):
        for stamp in (0, 990, 1002):
            self.setUp(); self.client.stamp = stamp
            self.assertFalse(self.connect()["control_ready"])
            self.assertEqual(self.move()["result"], "Rejected")
    def test_compliant_and_unknown_compliance_refuse_motion(self):
        for mode in (True, None):
            self.setUp(); self.client.compliant = mode
            self.assertFalse(self.connect()["control_ready"])
            self.assertEqual(self.move()["result"], "Rejected")
    def test_bounded_delta_and_fresh_start_rechecked_at_dispatch(self):
        self.connect(); self.client.position = -0.18
        self.assertEqual(self.move()["result"], "Rejected")
        self.assertFalse(self.client.commands)
    def test_single_target_waits_for_physical_feedback(self):
        self.connect(); self.assertEqual(self.move()["result"], "Accepted")
        self.assertEqual(len(self.client.commands), 1)
        self.assertFalse(any(r["result"] == "Completed" for r in self.polls(2)))
        self.client.position = 0.05
        self.assertTrue(any(r["result"] == "Completed" for r in self.polls()))
    def test_duplicate_motion_does_not_write_twice(self):
        self.connect(); first = self.move(); second = self.move()
        self.assertEqual(first["result"], second["result"])
        self.assertEqual(len(self.client.commands), 1)
        self.assertGreater(second["sequence"], first["sequence"])
    def test_ambiguous_motion_delivery_cannot_retry(self):
        self.connect(); self.client.fail_command = True
        self.assertEqual(self.move()["result"], "Failed")
        self.assertEqual(self.move()["result"], "Failed")
        self.assertEqual(len(self.client.commands), 1)
        self.assertEqual(self.op("release", "release")[0]["result"], "Rejected")
    def test_timeout_does_not_infer_completion_or_release(self):
        self.connect(); self.move(); self.clock.advance(3)
        self.assertTrue(any(r["result"] == "Failed" for r in self.op("poll")))
        self.assertEqual(len(self.client.commands), 1)
        self.assertEqual(self.op("release", "release")[0]["result"], "Rejected")
    def test_read_only_stop_release_is_honest_and_has_no_commands(self):
        self.connect({}); stop = self.op("stop", "stop")[0]
        self.assertEqual(stop["result"], "ReadOnlyClosed")
        self.assertIn("no motion was commanded", stop["message"])
        self.assertEqual(self.op("release", "release")[0]["kind"], "released")
        self.assertTrue(self.client.closed)
        self.assertFalse(self.client.commands)
    def test_stop_uses_fresh_current_position_and_stable_feedback(self):
        self.connect(); self.move(); self.client.position = 0.02
        self.assertEqual(self.op("stop", "stop")[0]["result"], "Running")
        self.assertEqual(self.client.commands[-1][1], 0.02)
        self.assertEqual(self.op("release", "release")[0]["result"], "Rejected")
        self.assertTrue(any(r["result"] == "StopVerified" for r in self.polls()))
        self.clock.advance()
        self.assertEqual(self.op("release", "release2")[0]["kind"], "released")
    def test_changed_or_expired_stop_evidence_cannot_release_or_replay(self):
        for change in ("position", "goal", "clock"):
            self.setUp(); self.connect(); self.move()
            self.op("stop", "stop"); self.polls()
            if change == "clock":
                self.clock.advance(1)
            else:
                setattr(self.client, change, 0.05)
                self.clock.advance()
            self.assertEqual(self.op("stop", "stop")[0]["result"], "Rejected")
            self.assertEqual(self.op("release", "release")[0]["result"], "Rejected")
    def test_control_readiness_remains_true_during_motion(self):
        self.connect(); self.move()
        self.assertTrue(self.op("poll")[-1]["control_ready"])
    def test_failed_start_without_client_can_close_read_only(self):
        def fail(_):
            raise ImportError("sensitive local runtime path MUST_NOT_LEAK")
        self.bridge.client_factory = fail
        self.assertEqual(self.connect()["result"], "Failed")
        self.assertEqual(self.op("stop", "stop")[0]["result"], "ReadOnlyClosed")
        self.assertEqual(self.op("release", "release")[0]["kind"], "released")
    def test_missing_actual_sdk_metadata_can_close_without_motion(self):
        from unittest.mock import patch
        import importlib.metadata
        self.bridge.client_factory = ReachyRpcClient
        with patch("reachy_bridge.importlib.metadata.version", side_effect=importlib.metadata.PackageNotFoundError):
            self.assertEqual(self.connect()["result"], "Failed")
        self.assertEqual(self.op("stop", "stop")[0]["result"], "ReadOnlyClosed")
        self.assertEqual(self.op("release", "release")[0]["kind"], "released")
    def test_acknowledgement_and_same_cached_timestamp_never_verify_stop(self):
        self.connect(); self.move(); self.client.position = 0.02
        self.op("stop", "stop"); self.client.stamp = self.clock.now
        self.assertFalse(any(r["result"] == "StopVerified" for r in self.polls(4)))
        self.assertFalse(self.bridge.stop_verified)
    def test_changing_positions_restart_stability_window(self):
        self.connect(); self.move(); self.client.position = 0.02; self.op("stop", "stop")
        self.polls(1); self.client.position = 0.03; self.polls(1)
        self.client.position = 0.02
        self.assertFalse(any(r["result"] == "StopVerified" for r in self.polls(2)))
        self.assertTrue(any(r["result"] == "StopVerified" for r in self.polls(1)))
    def test_stop_disarms_and_no_queued_motion_restart(self):
        self.connect(); self.move(); self.op("stop", "stop"); self.polls()
        self.assertEqual(self.move("new-move")["result"], "Rejected")
        self.assertEqual(len(self.client.commands), 2)
    def test_reader_priority_stop_flag_blocks_dispatch(self):
        self.connect(); self.bridge.stop_pending.set()
        self.assertEqual(self.move()["result"], "Rejected")
        self.assertFalse(self.client.commands)
    def test_stale_session_never_moves_or_stops_current_session(self):
        self.connect()
        for op in ("move", "stop", "release"):
            r = self.bridge.process({"protocol": 1, "generation": "33333333333333333333333333333333", "op": op, "request": "old", "preset": "synthetic-test"})[0]
            self.assertEqual(r["result"], "Rejected")
        self.assertFalse(self.client.commands)
    def test_transport_failure_does_not_leak_raw_exception(self):
        self.connect(); self.move(); self.client.fail_read = True
        r = self.op("poll")[0]
        self.assertEqual(r["result"], "Failed")
        self.assertNotIn("MUST_NOT_LEAK", json.dumps(r))
        self.assertEqual(self.op("release", "release")[0]["result"], "Rejected")
    def test_unsupported_action_and_cross_operation_duplicate(self):
        self.connect(); self.move()
        self.assertEqual(self.op("stop", "move")[0]["result"], "Rejected")
        self.assertEqual(self.op("restart", "restart")[0]["result"], "Rejected")
        self.assertEqual(len(self.client.commands), 1)
    def test_selected_robot_application_are_checked(self):
        r = self.bridge.process({"protocol": 1, "generation": "44444444444444444444444444444444", "op": "connect",
            "robot": "spot", "application": "exercise-trainer"})[0]
        self.assertEqual(r["result"], "Rejected")
        self.assertFalse(self.client.commands)
    def test_invalid_protocol_and_generation_never_connect(self):
        for msg in ({}, {"protocol": 2}, {"protocol": 1, "op": "connect",
            "robot": "reachy", "application": "personal-trainer", "generation": True}):
            self.assertEqual(self.bridge.process(msg)[0]["result"], "Rejected")
        for invalid in ("not-guid", "4" * 31, "g" * 32, 4):
            self.assertEqual(self.bridge.process({"protocol": 1, "op": "connect", "robot": "reachy",
                "application": "personal-trainer", "generation": invalid})[0]["result"], "Rejected")


SDK_ENABLED = "--sdk" in sys.argv
if SDK_ENABLED:
    sys.argv.remove("--sdk")
    import grpc
    from concurrent.futures import ThreadPoolExecutor
    from google.protobuf.wrappers_pb2 import FloatValue, BoolValue
    from google.protobuf.timestamp_pb2 import Timestamp
    from reachy_sdk_api import joint_pb2 as pb, joint_pb2_grpc as rpc, config_pb2 as cfg, config_pb2_grpc as crpc

    class LoopbackJoint(rpc.JointServiceServicer):
        def __init__(self):
            self.writes = []
            self.position = 0.0
            self.goal = 0.0
            self.stale = False
            self.clock_lead = 0.0
            self.fixed_stamp = None
            self.read_count = 0
            self.fail = False
        def GetAllJointsId(self, request, context):
            return pb.JointsId(names=["r_elbow_pitch"], uids=[7])
        def GetJointsState(self, request, context):
            self.read_count += 1
            if self.fail:
                context.abort(grpc.StatusCode.UNAVAILABLE, "sensitive-server-detail-MUST_NOT_LEAK")
            stamp = Timestamp()
            seconds = self.fixed_stamp
            if seconds is None:
                seconds = time.time() + self.clock_lead - (10 if self.stale else 0)
            stamp.FromNanoseconds(int(seconds * 1e9))
            return pb.JointsState(ids=[pb.JointId(name="r_elbow_pitch")],
                states=[pb.JointState(present_position=FloatValue(value=self.position),
                    compliant=BoolValue(value=False), goal_position=FloatValue(value=self.goal))], timestamp=stamp)
        def SendJointsCommands(self, request, context):
            self.writes.append(request)
            self.goal = request.commands[0].goal_position.value
            return pb.JointsCommandAck(success=True)

    class LoopbackConfig(crpc.ConfigServiceServicer):
        def GetReachyConfig(self, request, context):
            return cfg.ConfigReachy(generation=2023, config="synthetic-only")


@unittest.skipUnless(SDK_ENABLED, "Run --sdk with the pinned Reachy runtime for actual protobuf/gRPC loopback")
class SdkTests(unittest.TestCase):
    def setUp(self):
        self.service = LoopbackJoint()
        self.server = grpc.server(ThreadPoolExecutor(max_workers=3))
        rpc.add_JointServiceServicer_to_server(self.service, self.server)
        crpc.add_ConfigServiceServicer_to_server(LoopbackConfig(), self.server)
        self.port = self.server.add_insecure_port("127.0.0.1:0")
        self.endpoint = f"127.0.0.1:{self.port}"
        self.server.start()
        self.bridge = ReachyBridge()
    def tearDown(self):
        if self.bridge.client:
            self.bridge.client.close()
        self.server.stop(0).wait()
    def connect(self):
        return self.bridge.process({"protocol": 1, "generation": "44444444444444444444444444444444", "op": "connect",
            "robot": "reachy", "application": "personal-trainer", "instance": "loopback",
            "host": self.endpoint, "profile": valid_profile()})[0]
    def test_pinned_sdk_reads_identity_and_positions_without_mutation(self):
        r = self.connect()
        self.assertEqual(r["kind"], "state")
        self.assertTrue(r["control_ready"])
        self.assertFalse(self.service.writes)
        self.assertEqual(self.service.read_count, 1)
    def test_shared_csharp_dto_empty_fields_are_accepted(self):
        r = self.bridge.process({"protocol": 1, "generation": "44444444444444444444444444444444", "op": "connect",
            "robot": "reachy", "application": "personal-trainer", "instance": "loopback", "host": self.endpoint,
            "request": "", "preset": "", "username": "", "password": "", "profile": valid_profile()})[0]
        self.assertTrue(r["capability"])
        self.assertIsInstance(r["control_ready"], bool)
        self.assertIsInstance(r["capability"], bool)
        self.assertEqual(r["generation"], "44444444444444444444444444444444")
        self.assertIsInstance(r["sequence"], int)
        self.assertIsInstance(r["age_seconds"], float)
    def test_real_wire_command_never_sets_compliance_torque_or_pid(self):
        self.connect()
        r = self.bridge.process({"protocol": 1, "generation": "44444444444444444444444444444444", "op": "move", "request": "move", "preset": "synthetic-test"})[0]
        self.assertEqual(r["result"], "Accepted")
        self.assertEqual(len(self.service.writes), 1)
        cmd = self.service.writes[0].commands[0]
        self.assertAlmostEqual(cmd.goal_position.value, 0.05)
        self.assertAlmostEqual(cmd.speed_limit.value, 0.02)
        for field in ("compliant", "torque_limit", "pid"):
            self.assertFalse(cmd.HasField(field))
    def test_actual_rpc_failure_sanitized(self):
        self.connect(); self.service.fail = True
        r = self.bridge.process({"protocol": 1, "generation": "44444444444444444444444444444444", "op": "poll"})[0]
        self.assertEqual(r["kind"], "error")
        self.assertNotIn("MUST_NOT_LEAK", json.dumps(r))
    def test_stale_sensor_data_cannot_arm(self):
        self.service.stale = True
        self.assertFalse(self.connect()["control_ready"])
    def test_reachy_2023_accepts_bounded_clock_lead_but_never_refits_it(self):
        self.service.clock_lead = 1.8
        self.assertTrue(self.connect()["control_ready"])
        poll = {"protocol": 1, "generation": self.bridge.generation, "op": "poll"}
        self.assertTrue(self.bridge.process(poll)[-1]["control_ready"])
        self.service.fixed_stamp = self.bridge.client.last_response_stamp
        self.assertFalse(self.bridge.process(poll)[-1]["control_ready"])
        self.service.fixed_stamp = None
        self.service.clock_lead = 3.8
        self.assertFalse(self.bridge.process(poll)[-1]["control_ready"])
        self.assertFalse(self.service.writes)
    def test_large_clock_lead_is_not_accepted_at_startup(self):
        self.service.clock_lead = 10.0
        self.assertFalse(self.connect()["control_ready"])
        self.assertFalse(self.service.writes)
    def test_invalid_endpoint_failed_start_can_stop_release(self):
        self.endpoint = "127.0.0.1"
        self.assertEqual(self.connect()["result"], "Rejected")
        self.assertEqual(self.bridge.process({"protocol": 1, "generation": "44444444444444444444444444444444",
            "op": "stop", "request": "stop"})[0]["result"], "ReadOnlyClosed")
        self.assertEqual(self.bridge.process({"protocol": 1, "generation": "44444444444444444444444444444444",
            "op": "release", "request": "release"})[0]["kind"], "released")
    def test_stdio_production_bridge_connect_stop_release(self):
        process = subprocess.Popen([sys.executable, "-u", str(Path(__file__).with_name("reachy_bridge.py"))],
            stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
            text=True, encoding="utf-8")
        try:
            def send(msg):
                process.stdin.write(json.dumps(msg) + "\n"); process.stdin.flush()
                return json.loads(process.stdout.readline())
            state = send({"protocol": 1, "generation": "44444444444444444444444444444444", "op": "connect", "robot": "reachy",
                "application": "personal-trainer", "instance": "loopback", "host": self.endpoint, "profile": {}})
            self.assertEqual(state["kind"], "state")
            self.assertFalse(state["control_ready"])
            stale = send({"protocol": 1, "generation": "33333333333333333333333333333333", "op": "move", "request": "stale", "preset": "synthetic-test"})
            self.assertEqual(stale["result"], "Rejected")
            stop = send({"protocol": 1, "generation": "44444444444444444444444444444444", "op": "stop", "request": "stop"})
            self.assertIn("no motion was commanded", stop["message"])
            released = send({"protocol": 1, "generation": "44444444444444444444444444444444", "op": "release", "request": "release"})
            self.assertEqual(released["kind"], "released")
            process.wait(timeout=5)
            self.assertEqual(process.returncode, 0)
            self.assertFalse(self.service.writes)
        finally:
            if process.poll() is None:
                process.kill(); process.wait()
            for stream in (process.stdin, process.stdout, process.stderr):
                stream.close()


if __name__ == "__main__":
    unittest.main(verbosity=2)

