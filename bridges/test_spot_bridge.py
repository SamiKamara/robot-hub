"""Offline control-boundary and actual-protobuf SDK doubles. Never contact a robot."""
import copy
import contextlib
import io
import json
import math
from pathlib import Path
import queue
import subprocess
import sys
import threading
import time
import unittest
from unittest.mock import patch

import spot_bridge as bridge


def reviewed_profile(robot_version=bridge.SDK_VERSION):
    # Synthetic test values only, never an example physical profile.
    return {"expected_version": robot_version, "expected_serial": "SYNTHETIC-SERIAL",
            "sdk_version": bridge.SDK_VERSION, "joint": "body_pitch", "units": "rad",
            "preset": "synthetic-pitch", "minimum": -0.2, "maximum": 0.2, "target": 0.02,
            "rate": 0.01, "maximum_delta": 0.03, "timeout": 6.0, "freshness": 0.5,
            "tolerance": 0.005, "reviewed": True, "identity_reviewed": True,
            "stop_reviewed": True, "estop_verified": True, "estop_config_id": "synthetic-config",
            "estop_endpoint_id": "synthetic-independent-estop", "stop_mode": "safe_power_off",
            "stop_velocity_tolerance": 0.001, "stop_samples": 2}


def stand_only_profile():
    profile = reviewed_profile()
    for key in ("minimum", "maximum", "target", "rate", "maximum_delta", "tolerance"):
        profile.pop(key)
    profile.update(stand_only=True, preset="stand", power_on_reviewed=True)
    return profile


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
        self.power_complete = self.power_failed = self.fail_power = False
        self.feedback_age = 0.01
        self.feedback_failed = False
        self.data = {"instance": "SYNTHETIC-SERIAL", "version": bridge.SDK_VERSION,
                     "position": 0.0, "age_seconds": 0.01, "stamp": 1.0, "velocity": 0.0,
                     "powered": True, "power_off": False, "faulted": False, "time_sync": True, "upright": True,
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

    def power_on(self):
        self.calls.append("power_on")
        if self.fail_power:
            raise ConnectionError("synthetic-password ambiguous power delivery")
        return 201

    def power_feedback(self, command_id):
        self.calls.append("power_feedback")
        return {"complete": self.power_complete, "failed": self.power_failed}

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

    def interrupt_keepalive(self):
        self.calls.append("interrupt_keepalive")
        self.alive = False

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

    def feedback(self, command_id, stopping=False, **kwargs):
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
    def test_stand_only_profile_needs_no_custom_pitch_calibration_and_forbids_pitch_requests(self):
        self.sdk.data["position"] = 0.28  # No invented neutral-pitch target or old fixture range.
        event = self.connect(stand_only_profile())[0]
        self.assertTrue(event["acquire_allowed"])
        self.assertTrue(event["capability"])
        self.assertIn("standard stand only", event["summary"])
        self.send("acquire", request="a")
        self.assertEqual(self.send("move", request="pitch", preset="synthetic-pitch")[0]["result"], "Rejected")
        self.assertEqual(self.send("move", request="stand", preset="stand")[0]["result"], "Accepted")
        self.sdk.command_complete = True
        self.assertFalse(any(e.get("result")=="Completed" for e in self.send("poll")))
        self.assertTrue(any(e.get("result")=="Completed" for e in self.send("poll")))
        self.assertNotIn("pose", self.sdk.calls)
        self.assertEqual(self.sdk.calls.count("stand"),1)

    def test_stand_only_completion_rejects_repeated_samples_unsettled_state_and_missing_feedback(self):
        self.connect(stand_only_profile())
        self.send("acquire", request="a")
        self.send("move", request="stand", preset="stand")
        for _ in range(3): self.send("poll")
        self.assertIsNotNone(self.bridge.active)
        self.sdk.command_complete = True
        self.sdk.data["velocity"] = 0.5
        for _ in range(3): self.send("poll")
        self.assertIsNotNone(self.bridge.active)
        self.sdk.data["velocity"] = 0
        self.sdk.same_stamp = True
        for _ in range(3): self.send("poll")
        self.assertIsNotNone(self.bridge.active)
        self.sdk.same_stamp = False
        self.send("poll")
        self.assertTrue(any(e.get("result")=="Completed" for e in self.send("poll")))

    def test_stand_only_profile_still_requires_identity_shutdown_review_and_valid_monitoring(self):
        for key,value in (("expected_serial",""),("reviewed",False),("identity_reviewed",False),
                          ("stop_reviewed",False),("estop_verified",False),("timeout",0),
                          ("freshness",float("nan")),("stop_velocity_tolerance",0),("stop_samples",1),
                          ("preset","synthetic-pitch")):
            with self.subTest(key=key):
                self.setUp()
                profile=stand_only_profile()
                profile[key]=value
                event=self.connect(profile)[0]
                self.assertFalse(event["acquire_allowed"])
                self.assertEqual(self.send("acquire",request="a")[0]["result"],"Rejected")
                self.assertNotIn("acquire",self.sdk.calls)
        self.setUp()
        self.sdk.data["upright"]=False
        self.assertFalse(self.connect(stand_only_profile())[0]["acquire_allowed"])

    def test_acquire_admission_reflects_faults_emergency_readiness_and_real_review(self):
        for key,value in (("faulted",True),("estop_none",False),("estop_config_id","changed"),
                          ("age_seconds",3),("upright",False),("version","5.2.2")):
            with self.subTest(key=key):
                self.setUp()
                self.sdk.data[key]=value
                events=self.connect(stand_only_profile())
                self.assertFalse(any(e.get("acquire_allowed") for e in events))
    def prepare_power(self, external=False):
        profile = reviewed_profile()
        profile["power_on_reviewed"] = True
        if external:
            profile.update(emergency_mode="external", external_stop_description="Independent radio power cutoff",
                           estop_config_id="", estop_endpoint_id="")
            self.sdk.data.update(estop_config_id="", estop_endpoints=[])
        self.sdk.data.update(powered=False, power_off=True)
        self.connect(profile)
        self.send("acquire", request="a")

    def test_explicit_power_needs_ownership_and_measured_completion_never_stands(self):
        self.prepare_power()
        self.assertTrue(self.send("poll")[0]["power_on_allowed"])
        self.assertEqual(self.send("power_on", request="p")[0]["result"], "Accepted")
        self.assertEqual(self.send("power_on", request="p")[0]["result"], "Rejected")
        self.assertEqual(self.send("power_on", request="p2")[0]["result"], "Rejected")
        self.assertFalse(any(e.get("result") == "Completed" for e in self.send("poll")))
        self.sdk.power_complete = True
        self.assertFalse(any(e.get("result") == "Completed" for e in self.send("poll")))
        self.sdk.data.update(powered=True, power_off=False)
        events = self.send("poll")
        self.assertTrue(any(e.get("result") == "Completed" for e in events))
        self.assertTrue(events[0]["control_ready"])
        self.assertFalse(events[0]["power_on_allowed"])
        self.assertNotIn("stand", self.sdk.calls)
        self.assertNotIn("pose", self.sdk.calls)
        self.assertEqual(self.sdk.calls.count("power_on"), 1)

    def test_power_preflight_rejects_missing_review_inversion_fault_stale_state_and_lost_control(self):
        for field, value in (("upright", False), ("faulted", True), ("age_seconds", 10),
                             ("time_sync", False), ("power_off", False), ("estop_none", False)):
            with self.subTest(field=field):
                self.setUp()
                self.prepare_power()
                self.sdk.data[field] = value
                self.assertEqual(self.send("power_on", request="p")[0]["result"], "Rejected")
                self.assertNotIn("power_on", self.sdk.calls)
        self.setUp()
        self.sdk.data.update(powered=False, power_off=True)
        self.connect(reviewed_profile())
        self.assertEqual(self.send("power_on", request="p")[0]["result"], "Rejected")
        self.send("acquire", request="a")
        self.assertEqual(self.send("power_on", request="p")[0]["result"], "Rejected")
        self.assertNotIn("power_on", self.sdk.calls)
        self.setUp()
        self.prepare_power()
        self.sdk.alive = False
        self.assertEqual(self.send("power_on", request="p")[0]["result"], "Rejected")

    def test_external_cutoff_supports_only_reviewed_unchanged_empty_endpoint_configuration(self):
        self.prepare_power(external=True)
        self.assertTrue(self.bridge.owned)
        self.assertEqual(self.send("power_on", request="p")[0]["result"], "Accepted")
        for change in ({"estop_config_id": "changed"}, {"estop_endpoints": [{"id": "other"}]}, {"estop_none": False}):
            with self.subTest(change=change):
                self.setUp()
                self.prepare_power(external=True)
                self.sdk.data.update(change)
                self.assertEqual(self.send("power_on", request="p")[0]["result"], "Rejected")
                self.assertNotIn("power_on", self.sdk.calls)
        profile = reviewed_profile()
        profile.update(emergency_mode="external", external_stop_description="")
        with self.assertRaises(bridge.BridgeError):
            bridge.Profile.parse(profile)

    def test_stop_during_power_retains_late_startup_until_terminal_and_fresh_motor_off_samples(self):
        self.prepare_power()
        self.send("power_on", request="p")
        self.send("stop", request="s")
        self.sdk.stop_complete = True
        for _ in range(3):
            self.send("poll")
        self.assertFalse(self.bridge.stop_verified)
        self.assertEqual(self.send("release", request="r")[0]["result"], "Rejected")
        self.sdk.power_complete = True
        self.sdk.data.update(powered=True, power_off=False)
        self.send("poll")
        self.assertFalse(self.bridge.stop_verified)
        self.sdk.data.update(powered=False, power_off=True)
        self.send("poll")
        self.send("poll")
        self.assertTrue(self.bridge.stop_verified)
        self.assertEqual(self.send("power_on", request="late")[0]["result"], "Rejected")
        self.assertEqual(self.send("release", request="r")[0]["kind"], "released")
        self.assertEqual(self.sdk.calls.count("power_on"), 1)

    def test_ambiguous_power_delivery_and_timeout_do_not_replay_or_claim_safe_cleanup(self):
        self.prepare_power()
        self.sdk.fail_power = True
        self.assertEqual(self.send("power_on", request="p")[0]["kind"], "error")
        self.send("stop", request="s")
        self.sdk.stop_complete = True
        for _ in range(3):
            self.send("poll")
        self.assertFalse(self.bridge.stop_verified)
        self.assertEqual(self.send("release", request="r")[0]["result"], "Rejected")
        self.assertEqual(self.sdk.calls.count("power_on"), 1)
        self.setUp()
        self.prepare_power()
        self.send("power_on", request="p")
        self.now += bridge.POWER_TIMEOUT + 1
        self.assertTrue(any(e.get("result") == "Failed" for e in self.send("poll")))
        self.assertEqual(self.send("power_on", request="retry")[0]["result"], "Rejected")

    def test_native_preload_failure_is_sanitized_and_readonly_cleanable(self):
        original_import = __import__
        def broken_native(name, *args, **kwargs):
            if name == "numpy":
                raise ImportError("synthetic-password must not cross the protocol")
            return original_import(name, *args, **kwargs)
        messages = [dict(op="connect", robot="spot", application="exercise-trainer",
                         instance="synthetic", host="synthetic.invalid",
                         username="synthetic-user", password="synthetic-password"),
                    dict(op="stop", request="s"), dict(op="release", request="r")]
        encoded = [json.dumps(dict(protocol=1, generation="a" * 32, **m)) + "\n" for m in messages]
        class Input:
            def __init__(self): self.lines = queue.Queue()
            def readline(self, *_): return self.lines.get(timeout=3)
        input_stream = Input()
        input_stream.lines.put(encoded[0])
        class Output(io.StringIO):
            def write(self, value):
                result = super().write(value)
                if '"result":"Failed"' in value:
                    for line in encoded[1:] + [""]:
                        input_stream.lines.put(line)
                return result
        output = Output()
        with patch("builtins.__import__", side_effect=broken_native):
            bridge.run(input_stream, output)
        events = [json.loads(line) for line in output.getvalue().splitlines()]
        failure = next(event for event in events if event.get("result") == "Failed")
        self.assertEqual((failure["stage"], failure["code"]), ("runtime", "sdk_failure"))
        self.assertEqual(events[-1]["kind"], "released")
        self.assertNotIn("synthetic-password", output.getvalue())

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
        self.send("move", request="setup-stand", preset="stand")
        self.sdk.command_complete = True
        self.send("poll")
        self.sdk.command_complete = False

    def test_pitch_requires_real_completed_stand_and_does_not_enable_from_acceptance(self):
        self.connect(reviewed_profile())
        self.send("acquire", request="a")
        self.assertFalse(self.send("poll")[0]["pitch_allowed"])
        self.assertEqual(self.send("move", request="p0", preset="synthetic-pitch")[0]["result"], "Rejected")
        self.send("move", request="s", preset="stand")
        self.send("poll")
        self.assertFalse(self.bridge.standing_verified)
        self.sdk.command_complete = True
        self.send("poll")
        self.assertTrue(self.send("poll")[0]["pitch_allowed"])
        self.assertEqual(self.send("move", request="p1", preset="synthetic-pitch")[0]["result"], "Accepted")
        self.send("stop", request="stop")
        self.assertFalse(self.send("poll")[0]["pitch_allowed"])

    def test_motors_off_lease_interruption_latches_and_cleans_without_actuation(self):
        self.sdk.data.update(powered=False, power_off=True)
        self.connect(stand_only_profile())
        self.send("acquire", request="a")
        self.assertTrue(self.send("poll")[0]["fault_test_allowed"])
        events = self.send("test_lease_loss", request="loss")
        self.assertFalse(events[0]["fault_test_allowed"])
        self.assertTrue(self.bridge.faulted)
        self.assertEqual(self.send("power_on", request="p")[0]["result"], "Rejected")
        self.assertEqual(self.send("test_lease_loss", request="loss")[0]["result"], "Rejected")
        self.send("stop", request="stop")
        self.sdk.same_stamp=True
        for _ in range(3): self.send("poll")
        self.assertFalse(self.bridge.stop_verified)
        self.sdk.same_stamp=False
        self.send("poll"); self.send("poll")
        self.assertTrue(self.bridge.stop_verified)
        self.assertEqual(self.send("release", request="r")[0]["kind"], "released")
        for op in ("power_on","stand","pose","safe_stop"):
            self.assertNotIn(op,self.sdk.calls)

    def test_lease_interruption_requires_owned_fresh_settled_motors_off_before_any_actuation(self):
        for changes in ({"powered":True,"power_off":False},{"age_seconds":2},{"velocity":1},
                        {"instance":"other"},{"power_off":False},{"faulted":True}):
            self.setUp(); self.sdk.data.update(powered=False,power_off=True)
            self.connect(stand_only_profile()); self.send("acquire",request="a")
            self.sdk.data.update(changes)
            self.assertEqual(self.send("test_lease_loss",request="loss")[0]["result"],"Rejected")
            self.assertNotIn("interrupt_keepalive",self.sdk.calls)
        self.setUp(); self.sdk.data.update(powered=False,power_off=True)
        self.connect(stand_only_profile())
        self.assertEqual(self.send("test_lease_loss",request="loss")[0]["result"],"Rejected")
        self.send("acquire",request="a"); self.send("power_on",request="p")
        self.assertFalse(self.send("poll")[0]["fault_test_allowed"])
        self.assertEqual(self.send("test_lease_loss",request="loss")[0]["result"],"Rejected")

    def test_passive_stop_recovers_link_without_false_release_or_motor_commands(self):
        self.sdk.data.update(powered=False,power_off=True)
        self.connect(stand_only_profile()); self.send("acquire",request="a")
        self.send("stop",request="s"); self.sdk.fail_sample=True
        self.assertEqual(self.send("poll")[0]["kind"],"error")
        self.assertFalse(self.bridge.stop_verified)
        self.sdk.fail_sample=False
        self.send("poll"); self.send("poll")
        self.assertTrue(self.bridge.stop_verified)
        self.sdk.data.update(powered=True,power_off=False)
        self.assertEqual(self.send("release",request="r")[0]["result"],"Rejected")
        self.assertFalse(self.bridge.stop_verified)
        self.assertNotIn("release",self.sdk.calls)
        self.assertNotIn("safe_stop",self.sdk.calls)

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

    def test_only_literal_project_qualification_pairs_allow_reviewed_operator_control(self):
        self.assertEqual(bridge.SDK_VERSION, "5.2.0")
        self.assertEqual(bridge.OPERATOR_ROBOT_VERSIONS, {"5.2.0", "5.2.1"})
        for robot_version in ("5.2.0", "5.2.1"):
            with self.subTest(robot_version=robot_version):
                self.setUp()
                self.sdk.data["version"] = robot_version
                event = self.connect(reviewed_profile(robot_version))[0]
                self.assertTrue(event["capability"])
                self.assertFalse(event["control_ready"])
                self.assertFalse(event["control_owned"])
                self.assertIn("robot software " + robot_version, event["summary"])
                self.assertIn("SDK 5.2.0", event["summary"])
                self.assertTrue(self.send("acquire", request="a")[-1]["control_ready"])
                self.assertEqual(self.send("move", request="m", preset="stand")[0]["result"], "Accepted")
        for robot_version in ("5.2.2", "5.3.0", "6.0.0", "5.2.1rc1", "unknown"):
            with self.subTest(unsupported=robot_version):
                self.setUp()
                self.sdk.data["version"] = robot_version
                event = self.connect(reviewed_profile(robot_version))[0]
                self.assertFalse(event["capability"])
                self.assertIn("outside the H1 operator qualification allowlist", event["summary"])
                self.assertEqual(self.send("acquire", request="a")[0]["result"], "Rejected")
                self.assertNotIn("acquire", self.sdk.calls)

    def test_robot_521_unreviewed_or_wrong_sdk_profile_remains_readonly(self):
        for sdk_version, reviewed in (("5.2.0", False), ("5.2.1", True), ("5.1.9", True), ("", True)):
            with self.subTest(sdk_version=sdk_version, reviewed=reviewed):
                self.setUp()
                self.sdk.data["version"] = "5.2.1"
                profile = reviewed_profile("5.2.1")
                profile.update(sdk_version=sdk_version, reviewed=reviewed)
                event = self.connect(profile)[0]
                self.assertFalse(event["capability"] or event["control_ready"] or event["control_owned"])
                self.assertEqual(self.send("acquire", request="a")[0]["result"], "Rejected")
                self.assertNotIn("acquire", self.sdk.calls)
                self.assertNotIn("stand", self.sdk.calls)

    def test_robot_521_profile_requires_exact_observed_release_and_keeps_stop_cleanup_guarded(self):
        self.sdk.data["version"] = "5.2.0"
        self.connect(reviewed_profile("5.2.1"))
        self.assertEqual(self.send("acquire", request="a")[0]["result"], "Rejected")
        self.assertNotIn("acquire", self.sdk.calls)
        self.setUp()
        self.sdk.data["version"] = "5.2.1"
        self.connect(reviewed_profile("5.2.1"))
        self.send("acquire", request="a")
        self.sdk.data["version"] = "5.2.0"  # Even another listed release is not this reviewed instance's release.
        self.assertEqual(self.send("move", request="m", preset="stand")[0]["result"], "Rejected")
        self.assertNotIn("stand", self.sdk.calls)
        self.send("poll")
        self.assertTrue(self.bridge.faulted)
        self.assertEqual(self.send("stop", request="s")[0]["result"], "Accepted")
        self.assertIn("safe_stop", self.sdk.calls)
        self.sdk.stop_complete = True
        self.sdk.data.update(powered=False, power_off=True)
        self.send("poll")
        self.send("poll")
        self.assertFalse(self.bridge.stop_verified)
        self.assertTrue(self.bridge.owned)
        self.assertEqual(self.send("release", request="r")[0]["result"], "Rejected")
        self.assertNotIn("release", self.sdk.calls)
        self.assertNotIn("close", self.sdk.calls)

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

    def test_startup_validation_has_generation_and_does_not_need_command_guid(self):
        event = self.send("connect", robot="spot", application="exercise-trainer", instance="spot-lab",
                          host="https://invalid.invalid", username="synthetic-user", password="synthetic-password")[0]
        self.assertEqual((event["kind"], event["result"], event["stage"], event["code"]),
                         ("startup", "Failed", "validation", "invalid_configuration"))
        self.assertEqual(event["generation"], "a" * 32)
        self.assertNotIn("request", event)
        self.assertNotIn("connect", self.sdk.calls)

    def test_delayed_startup_within_budget_succeeds_but_late_sample_never_does(self):
        original_connect, original_sample = self.sdk.connect, self.sdk.sample
        def delayed_connect(*args):
            self.now += 16.0
            original_connect(*args)
        def delayed_sample():
            self.now += 3.0
            return original_sample()
        self.sdk.connect, self.sdk.sample = delayed_connect, delayed_sample
        self.assertEqual(self.connect()[0]["kind"], "state")
        self.assertFalse(self.bridge.owned)
        self.setUp()
        original_connect, original_sample = self.sdk.connect, self.sdk.sample
        self.sdk.connect, self.sdk.sample = delayed_connect, delayed_sample
        # The same delay is now made longer than the complete startup budget.
        def too_late_sample():
            self.now += 5.0
            return original_sample()
        self.sdk.sample = too_late_sample
        event = self.connect()[0]
        self.assertEqual((event["kind"], event["stage"], event["code"]),
                         ("startup", "measurement_validation", "startup_timeout"))
        self.assertIn("close", self.sdk.calls)
        self.assertIsNone(self.bridge.sdk)
        self.assertEqual(self.send("stop", request="s")[0]["result"], "ReadOnlyClosed")
        self.assertEqual(self.send("release", request="r")[0]["kind"], "released")

    def test_invalid_first_measurement_fails_without_state_or_ownership(self):
        for key, value in (("position", math.nan), ("velocity", math.inf), ("age_seconds", 5.0),
                           ("stamp", math.nan), ("time_sync", False)):
            with self.subTest(key=key):
                self.setUp()
                self.sdk.data[key] = value
                event = self.connect()[0]
                self.assertEqual((event["kind"], event["stage"], event["code"]),
                                 ("startup", "measurement_validation", "invalid_measurement"))
                self.assertFalse(self.bridge.owned)
                self.assertIsNone(self.bridge.sdk)

    def test_startup_resamples_stale_read_only_state_before_allowing_control(self):
        original_sample=self.sdk.sample
        self.sdk.data['age_seconds']=2.0

        def stale_then_fresh():
            sample=original_sample()
            self.sdk.data['age_seconds']=.02
            return sample

        self.sdk.sample=stale_then_fresh
        event=self.connect(stand_only_profile())[0]
        self.assertEqual(event['kind'],'state')
        self.assertAlmostEqual(event['age_seconds'],.02)
        self.assertEqual(self.sdk.calls.count('sample'),2)
        self.assertNotIn('acquire',self.sdk.calls)

    def test_failed_startup_cleanup_must_acknowledge_sdk_close(self):
        self.sdk.fail_auth = True
        original_close = self.sdk.close
        self.sdk.close = lambda: (_ for _ in ()).throw(RuntimeError("synthetic-password cleanup failed"))
        with patch("sys.stdout", io.StringIO()):
            self.assertEqual(self.connect()[0]["kind"], "startup")
        self.assertIs(self.bridge.sdk, self.sdk)
        self.send("stop", request="s")
        self.assertEqual(self.send("release", request="r")[0]["kind"], "error")
        self.assertIs(self.bridge.sdk, self.sdk)
        self.sdk.close = original_close
        self.assertEqual(self.send("release", request="r")[0]["kind"], "released")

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
        self.assertEqual(self.sdk.calls.count("stand"), 1)  # Only the completed setup stand.
        self.assertNotIn("pose", self.sdk.calls)

    def test_pitch_is_one_attempt_per_session_during_and_after_completion_or_neutral_stand(self):
        self.ready()
        self.assertTrue(self.send("poll")[0]["pitch_allowed"])
        self.assertEqual(self.send("move", request="first-pitch", preset="synthetic-pitch")[0]["result"], "Accepted")
        self.assertFalse(self.send("poll")[0]["pitch_allowed"])
        before = list(self.sdk.calls)
        for index in range(10):
            self.assertEqual(self.send("move", request=f"rapid-{index}", preset="synthetic-pitch")[0]["result"], "Rejected")
        self.assertEqual(self.sdk.calls, before)  # Repeated clicks cannot even start extra read RPCs.
        self.sdk.command_complete = True
        self.sdk.data["position"] = 0.02
        self.assertEqual(self.send("poll")[-1]["result"], "Completed")
        self.assertEqual(self.send("move", request="neutral", preset="stand")[0]["result"], "Accepted")
        self.sdk.data["position"] = 0.0
        self.assertEqual(self.send("poll")[-1]["result"], "Completed")
        self.assertFalse(self.send("poll")[0]["pitch_allowed"])
        self.assertEqual(self.send("move", request="after-neutral", preset="synthetic-pitch")[0]["result"], "Rejected")
        self.assertEqual(self.sdk.calls.count("pose"), 1)
        self.assertEqual(self.send("stop", request="stop")[0]["result"], "Accepted")
        self.assertEqual(self.sdk.calls.count("safe_stop"), 1)

    def test_pitch_ambiguous_delivery_consumes_trial_and_preserves_stop(self):
        self.ready()
        def ambiguous_pose(sample, profile):
            self.sdk.calls.append("pose")
            raise ConnectionError("synthetic-password must remain private")
        self.sdk.pose = ambiguous_pose
        event = self.send("move", request="ambiguous-pitch", preset="synthetic-pitch")[0]
        self.assertEqual(event["kind"], "error")
        self.assertTrue(self.bridge.pitch_attempted)
        self.assertNotIn("synthetic-password", json.dumps(event))
        self.assertEqual(self.send("move", request="retry", preset="synthetic-pitch")[0]["result"], "Rejected")
        self.assertEqual(self.sdk.calls.count("pose"), 1)
        self.assertEqual(self.send("stop", request="stop")[0]["result"], "Accepted")
        self.assertIn("safe_stop", self.sdk.calls)

    def test_pitch_already_inside_reviewed_tolerance_never_sends_a_trajectory(self):
        self.ready()
        for offset in (-0.004, 0.0, 0.004):
            self.sdk.data["position"] = reviewed_profile()["target"] + offset
            self.assertFalse(self.send("poll")[0]["pitch_allowed"])
            self.assertEqual(self.send("move", request=f"near-{offset}", preset="synthetic-pitch")[0]["result"], "Rejected")
        self.assertNotIn("pose", self.sdk.calls)
        self.assertFalse(self.bridge.pitch_attempted)  # No command delivery was attempted.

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
                failure_event = next(e for e in events if e["kind"] == "startup" and e["result"] == "Failed")
                self.assertIn(failure_event["stage"], bridge.STARTUP_STAGES)
                self.assertIn(failure_event["code"], bridge.STARTUP_CODES)
                self.assertNotIn("synthetic-password", output.getvalue())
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
                while event["kind"] == "startup" and event["result"] == "Running":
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
        self.assertEqual(self.sdk.calls.count("stand"), 1)  # Priority STOP bypassed the new queued stand.
        events = [json.loads(l) for l in output.getvalue().splitlines()]
        self.assertEqual(events[0]["request"], "stop")
        self.assertEqual(events[0]["result"], "Accepted")
        self.assertEqual(events[-1]["result"], "Rejected")

    def test_priority_stop_interrupts_startup_before_first_sample_then_cleans(self):
        class QueueInput:
            def __init__(self): self.lines = queue.Queue()
            def readline(self, *_): return self.lines.get(timeout=3)
        input_stream, output = QueueInput(), io.StringIO()
        entered = threading.Event()
        def pending_connect(*_):
            self.sdk.calls.append("connect")
            entered.set()
            if not self.sdk.stop_requested.wait(timeout=2):
                raise RuntimeError("STOP was not delivered")
        self.sdk.connect = pending_connect
        worker = threading.Thread(target=bridge.run, args=(input_stream, output, self.bridge), daemon=True)
        worker.start()
        connect = dict(protocol=1, op="connect", generation="a" * 32, robot="spot", application="exercise-trainer",
                       instance="spot-lab", host="synthetic.invalid", username="synthetic-user", password="synthetic-password")
        input_stream.lines.put(json.dumps(connect) + "\n")
        self.assertTrue(entered.wait(timeout=2))
        # Progress has already reached the parent while the first SDK call is pending.
        progress = [json.loads(l) for l in output.getvalue().splitlines()]
        self.assertTrue(any(e["kind"] == "startup" and e["result"] == "Running" for e in progress))
        input_stream.lines.put(json.dumps(dict(protocol=1, op="stop", generation="a" * 32, request="s")) + "\n")
        input_stream.lines.put(json.dumps(dict(protocol=1, op="release", generation="a" * 32, request="r")) + "\n")
        worker.join(timeout=3)
        input_stream.lines.put("")  # Unblock the daemon reader after the release acknowledgement.
        self.assertFalse(worker.is_alive())
        events = [json.loads(l) for l in output.getvalue().splitlines()]
        failure = next(e for e in events if e["kind"] == "startup" and e["result"] == "Failed")
        self.assertEqual(failure["code"], "interrupted")
        self.assertTrue(any(e.get("result") == "ReadOnlyClosed" for e in events))
        self.assertEqual(events[-1]["kind"], "released")
        self.assertNotIn("sample", self.sdk.calls)
        self.assertNotIn("acquire", self.sdk.calls)
        self.assertNotIn("safe_stop", self.sdk.calls)
        self.assertIn("close", self.sdk.calls)
        self.assertIsNone(self.bridge.sdk)
        self.assertNotIn("synthetic-password", output.getvalue())

    def test_stop_queued_before_generation_binding_interrupts_only_matching_startup(self):
        class QueueInput:
            def __init__(self): self.lines = queue.Queue()
            def readline(self, *_): return self.lines.get(timeout=3)
        for stop_generation, interrupted in (("a" * 32, True), ("b" * 32, False)):
            with self.subTest(matching=interrupted):
                self.setUp()
                entered, continue_connect, noticed = threading.Event(), threading.Event(), threading.Event()
                original_handle, original_notice = self.bridge.handle, self.bridge.notice_stop
                def paused_handle(msg):
                    if msg.get("op") == "connect":
                        entered.set()
                        if not continue_connect.wait(timeout=2): raise RuntimeError("connect pause exceeded")
                    return original_handle(msg)
                def notice(msg):
                    original_notice(msg)
                    noticed.set()
                self.bridge.handle, self.bridge.notice_stop = paused_handle, notice
                input_stream, output = QueueInput(), io.StringIO()
                worker = threading.Thread(target=bridge.run, args=(input_stream, output, self.bridge), daemon=True)
                worker.start()
                connect = dict(protocol=1, op="connect", generation="a" * 32, robot="spot", application="exercise-trainer",
                               instance="spot-lab", host="synthetic.invalid", username="u", password="synthetic-password")
                input_stream.lines.put(json.dumps(connect) + "\n")
                self.assertTrue(entered.wait(timeout=2))
                input_stream.lines.put(json.dumps(dict(protocol=1, op="stop", generation=stop_generation, request="s")) + "\n")
                self.assertTrue(noticed.wait(timeout=2))
                input_stream.lines.put(json.dumps(dict(protocol=1, op="release", generation="a" * 32, request="r")) + "\n")
                continue_connect.set()
                worker.join(timeout=3)
                input_stream.lines.put("")
                self.assertFalse(worker.is_alive())
                events = [json.loads(l) for l in output.getvalue().splitlines()]
                self.assertEqual(events[-1]["kind"], "released")
                if interrupted:
                    failure = next(e for e in events if e["kind"] == "startup" and e["result"] == "Failed")
                    self.assertEqual(failure["code"], "interrupted")
                    self.assertNotIn("connect", self.sdk.calls)
                    self.assertNotIn("sample", self.sdk.calls)
                    self.assertTrue(any(e.get("result") == "ReadOnlyClosed" for e in events))
                else:
                    self.assertTrue(any(e["kind"] == "state" for e in events))
                    self.assertIn("sample", self.sdk.calls)
                    self.assertFalse(any(e.get("code") == "interrupted" for e in events))
                self.assertNotIn("acquire", self.sdk.calls)
                self.assertNotIn("safe_stop", self.sdk.calls)
                self.assertIsNone(self.bridge.sdk)


try:
    from bosdyn.api import basic_command_pb2, robot_command_pb2, trajectory_pb2
    from bosdyn.api.spot import robot_command_pb2 as spot_command_pb2
    from bosdyn.client.math_helpers import Quat, SE3Pose
    HAS_SDK = True
except ImportError:
    HAS_SDK = False


@unittest.skipUnless(HAS_SDK, "Install pinned requirements for the real-protobuf SDK-double checks.")
class ActualSDKDoubleChecks(unittest.TestCase):
    def test_small_future_feedback_wait_counts_actual_elapsed_without_clipping(self):
        from unittest.mock import Mock
        from google.protobuf.timestamp_pb2 import Timestamp
        adapter=bridge.SpotSDK();adapter.robot=Mock();adapter.robot.time_sec.return_value=20.
        clock=[100.];adapter.clock=lambda:clock[0]
        def wait(delay):
            self.assertAlmostEqual(delay,.001627)
            clock[0]+=.016  # Include Windows scheduling overhead.
        adapter.stop_requested.wait=Mock(side_effect=wait)
        age=adapter.feedback_age(Timestamp(seconds=20,nanos=627000))
        self.assertAlmostEqual(age,.015373)
        adapter.stop_requested.wait.assert_called_once()

    def test_feedback_wait_retains_large_future_stale_nonfinite_and_stop_failures(self):
        from unittest.mock import Mock
        from google.protobuf.timestamp_pb2 import Timestamp
        adapter=bridge.SpotSDK();adapter.robot=Mock();adapter.stop_requested.wait=Mock()
        for now in (19.98,22.,math.nan,math.inf):
            adapter.robot.time_sec.return_value=now
            age=adapter.feedback_age(Timestamp(seconds=20))
            self.assertFalse(0<=age<=1.)
        adapter.stop_requested.wait.assert_not_called()
        adapter.robot.time_sec.return_value=19.999
        adapter.stop_requested.wait.side_effect=lambda delay:adapter.stop_requested.set()
        with self.assertRaises(bridge.PollInterrupted):adapter.feedback_age(Timestamp(seconds=20))

    def test_actual_motor_power_uses_nonblocking_sdk_commands_and_bounded_feedback(self):
        from unittest.mock import Mock
        from bosdyn.api import power_pb2
        adapter = bridge.SpotSDK()
        adapter.power_client = Mock()
        adapter.power_client.power_command.return_value = power_pb2.PowerCommandResponse(
            status=power_pb2.STATUS_IN_PROGRESS, power_command_id=123)
        self.assertEqual(adapter.power_on(), 123)
        adapter.power_client.power_command.assert_called_once_with(
            power_pb2.PowerCommandRequest.REQUEST_ON_MOTORS, timeout=bridge.RPC_TIMEOUT)
        for status, complete, failed in ((power_pb2.STATUS_IN_PROGRESS,False,False),
                                        (power_pb2.STATUS_SUCCESS,True,False), (power_pb2.STATUS_FAULTED,False,True)):
            adapter.power_client.power_command_feedback.return_value=status
            self.assertEqual(adapter.power_feedback(123), {"complete":complete,"failed":failed})
        adapter.power_client.power_command_feedback.assert_called_with(123, timeout=bridge.RPC_TIMEOUT)
        adapter.stop_requested.set()
        with self.assertRaises(bridge.PollInterrupted): adapter.power_on()
        self.assertEqual(adapter.power_client.power_command.call_count, 1)

    def test_cold_native_import_with_open_stdin_reaches_failure_and_cleanup(self):
        # Keep all three pipes open, as Unity does. communicate(input) closes
        # stdin and hides the Windows NumPy import/reader deadlock.
        program = '''
import spot_bridge as bridge
def connect(self, *args):
    import bosdyn.client
    # Import the real native dependencies, but never create/contact a robot.
    raise bridge.StartupError("authentication", "sdk_failure")
bridge.SpotSDK.connect = connect
bridge.run()
'''
        process = subprocess.Popen([sys.executable, "-B", "-u", "-c", program],
            cwd=str(Path(bridge.__file__).resolve().parent),
            stdin=subprocess.PIPE, stdout=subprocess.PIPE, stderr=subprocess.PIPE,
            text=True, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        lines = queue.Queue()
        def read_output():
            for line in process.stdout:
                lines.put(line)
        reader = threading.Thread(target=read_output, daemon=True)
        reader.start()
        def send(message):
            process.stdin.write(json.dumps(dict(protocol=1, generation="a" * 32, **message)) + "\n")
            process.stdin.flush()
        def until(predicate):
            deadline = time.monotonic() + 8
            while True:
                try:
                    event = json.loads(lines.get(timeout=max(0.001, deadline - time.monotonic())))
                except queue.Empty:
                    self.fail("Cold stdio startup stalled with stdin still open.")
                if predicate(event):
                    return event
        try:
            send(dict(op="connect", robot="spot", application="exercise-trainer",
                      instance="synthetic", host="synthetic.invalid",
                      username="synthetic-user", password="synthetic-password"))
            failure = until(lambda event: event.get("result") == "Failed")
            self.assertEqual((failure["stage"], failure["code"]), ("authentication", "sdk_failure"))
            send(dict(op="stop", request="s"))
            until(lambda event: event.get("result") == "ReadOnlyClosed")
            send(dict(op="release", request="r"))
            until(lambda event: event.get("kind") == "released")
            self.assertEqual(process.wait(timeout=5), 0)
        finally:
            if process.poll() is None:
                process.kill()
            process.wait(timeout=5)
            reader.join(timeout=2)
            process.stdin.close()
            self.assertEqual(process.stderr.read(), "")
            process.stdout.close()
            process.stderr.close()

    def connection_double(self):
        from types import SimpleNamespace
        from unittest.mock import Mock, MagicMock
        from bosdyn.client.directory import DirectoryClient
        from bosdyn.client.estop import EstopClient
        from bosdyn.client.lease import LeaseClient
        from bosdyn.client.robot_command import RobotCommandClient
        from bosdyn.client.robot_id import RobotIdClient
        from bosdyn.client.robot_state import RobotStateClient
        from bosdyn.client.time_sync import TimeSyncClient
        from bosdyn.client.power import PowerClient
        classes = (DirectoryClient, RobotIdClient, RobotStateClient, EstopClient,
                   LeaseClient, RobotCommandClient, TimeSyncClient, PowerClient)
        clients = {cls.default_service_name: Mock() for cls in classes}
        services = [SimpleNamespace(name=cls.default_service_name, authority="synthetic.invalid") for cls in classes]
        clients[DirectoryClient.default_service_name].list.return_value = services
        robot = MagicMock()
        robot.ensure_client.side_effect = lambda name: clients[name]
        robot.time_sync = SimpleNamespace(has_established_time_sync=True, stopped=False)
        sdk = Mock(create_robot=Mock(return_value=robot))
        return robot, sdk, clients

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
        self.assertTrue(sample["upright"])
        self.assertIsNone(sample['battery_percent'])
        self.assertFalse(sample['low_battery_fault'])
        state.battery_states.add().charge_percentage.value = 4.6
        state.system_fault_state.faults.add(name='battery_fault', code=21)
        with patch.object(frame_helpers, 'get_a_tform_b', return_value=SE3Pose(0,0,0,Quat())):
            low_battery = adapter.sample()
        self.assertAlmostEqual(low_battery['battery_percent'],4.6,places=5)
        self.assertTrue(low_battery['low_battery_fault'] and low_battery['faulted'])
        fault = state.system_fault_state.faults[0]
        fault.code = 29
        fault.severity = robot_state_pb2.SystemFault.SEVERITY_WARN
        with patch.object(frame_helpers, 'get_a_tform_b', return_value=SE3Pose(0,0,0,Quat())):
            self.assertTrue(adapter.sample()['battery_maintenance_only'])
        fault.severity = robot_state_pb2.SystemFault.SEVERITY_CRITICAL
        with patch.object(frame_helpers, 'get_a_tform_b', return_value=SE3Pose(0,0,0,Quat())):
            self.assertFalse(adapter.sample()['battery_maintenance_only'])
        with patch.object(frame_helpers, "get_a_tform_b", return_value=SE3Pose(0,0,0,Quat.from_pitch(math.pi))):
            self.assertFalse(adapter.sample()["upright"])
        # Robot patch release is measured independently of the unchanged SDK.
        ident.software_release.version.patch_level = 1
        with patch.object(frame_helpers, "get_a_tform_b", return_value=SE3Pose(0.1, 0.2, 0.3, Quat.from_pitch(0.02))):
            self.assertEqual(adapter.sample()["version"], "5.2.1")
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
        self.assertTrue(factory.call_args.kwargs["keep_running_cb"]())
        adapter.interrupt_keepalive()
        self.assertFalse(factory.call_args.kwargs["keep_running_cb"]())
        keepalive.shutdown.assert_not_called()  # Fault admission must not block waiting for the worker.
        self.assertFalse(adapter.control_alive())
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
        import bosdyn.client
        robot, sdk, clients = self.connection_double()
        adapter = bridge.SpotSDK()
        with patch.object(bosdyn.client, "create_standard_sdk", return_value=sdk):
            adapter.connect("synthetic.invalid", "test-user", "test-password")
        self.assertEqual(robot.authenticate.call_count, 1)
        robot.authenticate.assert_called_once_with("test-user", "test-password", timeout=bridge.RPC_TIMEOUT)
        self.assertEqual(robot.ensure_client.call_count, 8)
        clients["power"].power_command.assert_not_called()
        clients["directory"].list.assert_called_once_with(timeout=bridge.RPC_TIMEOUT)
        robot.sync_with_services_list.assert_called_once()
        robot.sync_with_directory.assert_not_called()
        robot.power_on.assert_not_called()
        robot.power_off.assert_not_called()
        adapter.close()
        robot.__exit__.assert_called_once_with(None, None, None)
        robot.shutdown.assert_called_once()

    def test_each_runtime_sdk_package_must_keep_the_exact_public_pin(self):
        import bosdyn.client
        from unittest.mock import Mock
        for package in ("bosdyn-api", "bosdyn-client", "bosdyn-core"):
            with self.subTest(package=package):
                adapter = bridge.SpotSDK()
                factory = Mock()
                versions = lambda name: "5.2.1" if name == package else bridge.SDK_VERSION
                with patch.object(bridge.importlib.metadata, "version", side_effect=versions), \
                        patch.object(bosdyn.client, "create_standard_sdk", factory):
                    with self.assertRaises(bridge.StartupError) as raised:
                        adapter.connect("synthetic.invalid", "synthetic-user", "synthetic-password")
                self.assertEqual((raised.exception.stage, raised.exception.code), ("runtime", "sdk_failure"))
                factory.assert_not_called()
                self.assertIsNone(adapter.robot)

    def test_directory_and_authentication_fail_with_fixed_stage_code(self):
        import bosdyn.client
        from bosdyn.client.exceptions import TimedOutError
        for stage, code in (("authentication", "sdk_failure"), ("directory", "rpc_timeout")):
            with self.subTest(stage=stage):
                robot, sdk, clients = self.connection_double()
                adapter = bridge.SpotSDK()
                adapter.startup_deadline = time.monotonic() + bridge.STARTUP_TIMEOUT
                if stage == "authentication":
                    robot.authenticate.side_effect = RuntimeError("synthetic-password synthetic-token server message")
                else:
                    clients["directory"].list.side_effect = TimedOutError(None, "synthetic-password sensitive endpoint")
                with patch.object(bosdyn.client, "create_standard_sdk", return_value=sdk):
                    with self.assertRaises(bridge.StartupError) as raised:
                        adapter.connect("synthetic.invalid", "synthetic-user", "synthetic-password")
                self.assertEqual((raised.exception.stage, raised.exception.code), (stage, code))
                self.assertNotIn("synthetic-password", str(raised.exception))
                robot.sync_with_directory.assert_not_called()
                clients["robot-state"].get_robot_state.assert_not_called()
                adapter.close()

    def test_directory_missing_service_refuses_without_implicit_sdk_retry(self):
        import bosdyn.client
        robot, sdk, clients = self.connection_double()
        clients["directory"].list.return_value = []
        adapter = bridge.SpotSDK()
        adapter.startup_deadline = time.monotonic() + bridge.STARTUP_TIMEOUT
        with patch.object(bosdyn.client, "create_standard_sdk", return_value=sdk):
            with self.assertRaises(bridge.StartupError) as raised:
                adapter.connect("synthetic.invalid", "synthetic-user", "synthetic-password")
        self.assertEqual(raised.exception.stage, "directory")
        self.assertEqual(robot.ensure_client.call_args_list[0].args, ("directory",))
        self.assertEqual(robot.ensure_client.call_count, 1)
        robot.sync_with_directory.assert_not_called()
        adapter.close()

    def test_overall_budget_shrinks_rpc_timeout_and_rejects_late_response(self):
        from unittest.mock import Mock
        now = [1.0]
        adapter = bridge.SpotSDK(clock=lambda: now[0])
        adapter.startup_deadline = 2.0
        call = Mock()
        def late_response(**kwargs):
            now[0] = 2.01
            return object()
        call.side_effect = late_response
        with self.assertRaises(bridge.StartupError) as raised:
            adapter.read_rpc("state", call)
        call.assert_called_once_with(timeout=1.0)
        self.assertEqual((raised.exception.stage, raised.exception.code), ("state", "startup_timeout"))

    def test_first_sample_rpc_timeout_stops_before_further_reads(self):
        from unittest.mock import Mock
        from bosdyn.client.exceptions import TimedOutError
        adapter = bridge.SpotSDK()
        adapter.startup_deadline = time.monotonic() + bridge.STARTUP_TIMEOUT
        adapter.id_client = Mock()
        adapter.state_client = Mock()
        adapter.estop_client = Mock()
        adapter.state_client.get_robot_state.side_effect = TimedOutError(None, "synthetic-password response details")
        with self.assertRaises(bridge.StartupError) as raised:
            adapter.sample()
        self.assertEqual((raised.exception.stage, raised.exception.code), ("state", "rpc_timeout"))
        adapter.estop_client.get_config.assert_not_called()
        adapter.estop_client.get_status.assert_not_called()
        self.assertNotIn("synthetic-password", str(raised.exception))

    def test_time_sync_background_update_has_explicit_bounded_rpc(self):
        import bosdyn.client
        robot, sdk, clients = self.connection_double()
        original_update = clients["time-sync"].get_time_sync_update
        def ensure_client(name):
            if name == "robot-command":
                # Real RobotCommandClient.update_from touches robot.time_sync.
                # It must not start an unbounded update before our wrapper exists.
                clients["time-sync"].get_time_sync_update(previous_round_trip=None, clock_identifier=None)
                self.assertIn("timeout", original_update.call_args.kwargs)
            return clients[name]
        robot.ensure_client.side_effect = ensure_client
        adapter = bridge.SpotSDK()
        adapter.startup_deadline = time.monotonic() + bridge.STARTUP_TIMEOUT
        with patch.object(bosdyn.client, "create_standard_sdk", return_value=sdk):
            adapter.connect("synthetic.invalid", "synthetic-user", "synthetic-password")
        clients["time-sync"].get_time_sync_update(previous_round_trip=None, clock_identifier=None)
        self.assertGreater(original_update.call_args.kwargs["timeout"], 0)
        self.assertLessEqual(original_update.call_args.kwargs["timeout"], bridge.RPC_TIMEOUT)
        adapter.startup_deadline = None
        clients["time-sync"].get_time_sync_update(previous_round_trip=None, clock_identifier=None)
        self.assertEqual(original_update.call_args.kwargs["timeout"], bridge.RPC_TIMEOUT)
        adapter.close()

    def test_time_sync_wait_and_background_timeout_use_fixed_timeout_code(self):
        import bosdyn.client
        from bosdyn.client.exceptions import TimedOutError
        robot, sdk, clients = self.connection_double()
        adapter = bridge.SpotSDK()
        adapter.startup_deadline = time.monotonic() + bridge.STARTUP_TIMEOUT
        robot.time_sync.has_established_time_sync = False
        robot.time_sync.stopped = True
        robot.time_sync.thread_exception = TimedOutError(None, "synthetic-password sensitive background message")
        with patch.object(bosdyn.client, "create_standard_sdk", return_value=sdk):
            with self.assertRaises(bridge.StartupError) as raised:
                adapter.connect("synthetic.invalid", "synthetic-user", "synthetic-password")
        self.assertEqual((raised.exception.stage, raised.exception.code), ("time_sync", "rpc_timeout"))
        self.assertNotIn("synthetic-password", str(raised.exception))
        self.assertNotIn("robot-command", [call.args[0] for call in robot.ensure_client.call_args_list])
        adapter.close()

    def test_real_time_sync_thread_handles_deadline_and_unexpected_error_without_stderr(self):
        import bosdyn.client
        from bosdyn.client.time_sync import TimeSyncThread
        from unittest.mock import Mock
        for failure, code in (("deadline", "rpc_timeout"), ("unexpected", "sdk_failure")):
            with self.subTest(failure=failure):
                robot, sdk, clients = self.connection_double()
                sync_thread = TimeSyncThread(clients["time-sync"])
                class LazySync:
                    started = False
                    @property
                    def has_established_time_sync(self):
                        if not self.started:
                            self.started = True
                            sync_thread.start()
                        return sync_thread.has_established_time_sync
                    @property
                    def stopped(self): return sync_thread.stopped
                    @property
                    def thread_exception(self): return sync_thread.thread_exception
                robot.time_sync = LazySync()
                main_thread = threading.current_thread()
                adapter = bridge.SpotSDK(clock=lambda: 100.0 if failure == "deadline" and
                                         threading.current_thread() is not main_thread else 1.0)
                adapter.startup_deadline = 21.0
                original_update = clients["time-sync"].get_time_sync_update
                original_update.side_effect = RuntimeError("synthetic-password synthetic-token raw SDK error")
                errors, escaped = io.StringIO(), Mock()
                try:
                    with patch.object(bosdyn.client, "create_standard_sdk", return_value=sdk), \
                            patch.object(threading, "excepthook", escaped), contextlib.redirect_stderr(errors):
                        with self.assertRaises(bridge.StartupError) as raised:
                            adapter.connect("synthetic.invalid", "synthetic-user", "synthetic-password")
                    self.assertEqual((raised.exception.stage, raised.exception.code), ("time_sync", code))
                    escaped.assert_not_called()
                    self.assertEqual(errors.getvalue(), "")
                    self.assertNotIn("synthetic-password", str(sync_thread.thread_exception))
                    if failure == "deadline": original_update.assert_not_called()
                finally:
                    sync_thread.stop()
                    adapter.close()
        # No usable estimate arrives, even though the background thread is alive.
        robot, sdk, clients = self.connection_double()
        robot.time_sync.has_established_time_sync = False
        adapter = bridge.SpotSDK()
        adapter.startup_deadline = time.monotonic() + bridge.STARTUP_TIMEOUT
        started = time.monotonic()
        with patch.object(bosdyn.client, "create_standard_sdk", return_value=sdk), patch.object(bridge, "RPC_TIMEOUT", 0.05):
            with self.assertRaises(bridge.StartupError) as raised:
                adapter.connect("synthetic.invalid", "synthetic-user", "synthetic-password")
        self.assertEqual((raised.exception.stage, raised.exception.code), ("time_sync", "rpc_timeout"))
        self.assertLess(time.monotonic() - started, 1.0)
        adapter.close()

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

    def test_actual_pose_refuses_zero_or_near_target_trajectory_before_sdk_command(self):
        from unittest.mock import Mock
        p = bridge.Profile.parse(reviewed_profile())
        adapter = bridge.SpotSDK()
        adapter.command_client = Mock()
        for offset in (-0.004, 0.0, 0.004):
            measured = SE3Pose(0.1, 0.2, 0.3, Quat.from_pitch(p.target + offset))
            with self.assertRaises(bridge.BridgeError):
                adapter.pose({"pose": measured}, p)
        adapter.command_client.robot_command.assert_not_called()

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
