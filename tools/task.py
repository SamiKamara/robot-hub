"""Robot Hub developer commands. Standard-library Python 3.10+, no hardware activation."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import time
import tempfile
import shutil
from contextlib import contextmanager

ROOT = Path(__file__).resolve().parents[1]
PROJECT = ROOT / "unity"
RESULTS = ROOT / "test-results"
VERSION = "2022.3.62f3"


@contextmanager
def packaged_workspace(prefix):
    """Allow Windows player child processes a bounded time to release files."""
    directory = tempfile.TemporaryDirectory(prefix=prefix)
    owned = Path(directory.name).resolve()
    if owned.parent != Path(tempfile.gettempdir()).resolve():
        raise RuntimeError("Packaged test directory is outside the expected temporary root.")
    try:
        yield directory.name
    finally:
        deadline = time.monotonic() + 5
        while True:
            try:
                directory.cleanup()
                break
            except PermissionError:
                if time.monotonic() >= deadline:
                    raise
                time.sleep(0.1)


def editor_path():
    return Path(os.environ.get("UNITY_EDITOR", rf"C:\Program Files\Unity\Hub\Editor\{VERSION}\Editor\Unity.exe"))


def doctor():
    editor = editor_path()
    checks = {
        "pinned_version": f"m_EditorVersion: {VERSION}" in (PROJECT / "ProjectSettings/ProjectVersion.txt").read_text(),
        "editor_exists": editor.is_file(),
        "windows_support": (editor.parent / "Data/PlaybackEngines/windowsstandalonesupport").is_dir(),
    }
    if checks["editor_exists"]:
        try:
            found = subprocess.run([str(editor), "-version"], capture_output=True, text=True, timeout=30)
            checks["installed_version"] = found.returncode == 0 and VERSION in found.stdout
        except subprocess.TimeoutExpired:
            checks["installed_version"] = False
    print(json.dumps({"unity": str(editor), "core": checks, "optional": {
        "reachy_grpc": "isolated operator bridge; explicit runtime setup in bridges/SETUP.md",
        "spot_sdk": "isolated operator bridge; explicit runtime setup in bridges/SETUP.md",
        "robot_identity": "Spot public serial spot-BD-21510010 / release 5.2.1 observed 2026-10-22; SDK 5.2.0; live readback/H1/H2 evidence in docs/status/CURRENT.md; Reachy version unconfirmed", "cloud_audio": "English automatic half-duplex turns in ready live trainers; persisted Off; simulation functional acceptance recorded, physical trainer acoustics remain H2"}}, indent=2))
    return 0 if all(checks.values()) else 1


def run_unity(method, label, extra=()):
    RESULTS.mkdir(exist_ok=True)
    log = RESULTS / f"{label}.log"
    log.unlink(missing_ok=True)
    command = [str(editor_path()), "-batchmode", "-nographics", "-quit", "-projectPath", str(PROJECT),
               "-executeMethod", method, "-logFile", str(log), *extra]
    print("Running", label, "->", log, flush=True)
    result = subprocess.run(command, cwd=ROOT, timeout=900)
    content = log.read_text(errors="replace") if log.exists() else ""
    marker = "HUB_BUILD_PASS" if method.endswith("Build") else "HUB_CONTRACT_PASS"
    passed = result.returncode == 0 and marker in content
    record = {"command": command, "exit_code": result.returncode, "passed": passed,
              "time": time.strftime("%Y-%m-%dT%H:%M:%S%z")}
    if passed and method.endswith("Build"):
        build_dir = ROOT / "builds/windows"
        from package_reachy_runtime import package
        package(build_dir / "HardwareBridges" / "ReachyPython")
        files = {str(p.relative_to(build_dir)).replace("\\", "/"): hashlib.sha256(p.read_bytes()).hexdigest()
                 for p in sorted(build_dir.rglob("*")) if p.is_file() and p.name != "artifact.json"}
        digest = hashlib.sha256(json.dumps(files, sort_keys=True).encode()).hexdigest()
        record["artifact_sha256"] = digest
        (build_dir / "artifact.json").write_text(json.dumps({"sha256": digest, "files": files}, indent=2))
    (RESULTS / f"{label}.json").write_text(json.dumps(record, indent=2))
    print(json.dumps(record, indent=2))
    if not passed:
        print("\n".join(line for line in content.splitlines()
                        if "Exception" in line or "error" in line.lower() or "HUB_" in line))
    return 0 if passed else 1


def smoke():
    exe = ROOT / "builds/windows/RobotHub.exe"
    if not exe.exists():
        raise RuntimeError("Build first: python tools/task.py build windows")
    RESULTS.mkdir(exist_ok=True)
    log = RESULTS / "smoke.log"
    screenshot = RESULTS / "shell.png"
    captures = [screenshot] + [RESULTS / f"{robot}-{page}.png"
        for robot in ("reachy", "spot") for page in ("library", "session", "hardware")]
    captures.extend(RESULTS / name for name in ("spot-manual-session.png", "spot-manual-hardware.png",
                                                 "settings-short.png", "settings-long.png"))
    log.unlink(missing_ok=True)
    for capture in captures:
        capture.unlink(missing_ok=True)
    # No batchmode: exercise the actual player rendering and shell.
    result = subprocess.run([str(exe), "--hub-smoke", "--hub-screenshot", str(screenshot),
                             "-logFile", str(log)], cwd=exe.parent, timeout=90)
    content = log.read_text(errors="replace") if log.exists() else ""
    passed = result.returncode == 0 and "HUB_SMOKE_PASS" in content and all(p.exists() for p in captures)
    record = {"passed": passed, "exit_code": result.returncode,
              "exe_sha256": hashlib.sha256(exe.read_bytes()).hexdigest(), "screenshot": str(screenshot),
              "artifact_sha256": json.loads((exe.parent / "artifact.json").read_text())["sha256"],
              "scope": "shell and imported component API; no simulator/hardware acceptance"}
    (RESULTS / "smoke.json").write_text(json.dumps(record, indent=2))
    print(json.dumps(record, indent=2))
    return 0 if passed else 1


def simulation(robot, app):
    expected = {"reachy": "personal-trainer", "spot": "exercise-trainer"}
    if not robot or app != expected.get(robot):
        raise RuntimeError("Select an explicit matching --robot and --app (reachy/personal-trainer or spot/exercise-trainer).")
    exe = ROOT / "builds/windows/RobotHub.exe"
    if not exe.exists():
        raise RuntimeError("Build first: python tools/task.py build windows")
    RESULTS.mkdir(exist_ok=True)
    log = RESULTS / f"simulation-{robot}.log"
    captures = [RESULTS / f"{robot}-{stage}.png" for stage in ("initial", "moving", "stopped", "completed", "dialogue", "routine-moving", "routine-completed")]
    if robot == "spot": captures.extend(RESULTS / name for name in ("spot-body.png", "spot-round-moving.png", "spot-round-paused.png", "spot-round-completed.png"))
    for path in [log, *captures]:
        path.unlink(missing_ok=True)
    command = [str(exe), "--simulation-smoke", "--robot", robot, "--app", app,
               "--capture-dir", str(RESULTS), "-logFile", str(log)]
    result = subprocess.run(command, cwd=exe.parent, timeout=150)
    content = log.read_text(errors="replace") if log.exists() else ""
    passed = result.returncode == 0 and f"HUB_SIMULATION_PASS: {robot}/{app}" in content and all(p.exists() for p in captures)
    record = {"command": command, "passed": passed, "exit_code": result.returncode,
              "robot": robot, "app": app, "backend": "simulated", "dialogue": "fixture", "audio": "text-test",
              "artifact_sha256": json.loads((exe.parent / "artifact.json").read_text())["sha256"],
              "time": time.strftime("%Y-%m-%dT%H:%M:%S%z"),
              "screenshots": {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in captures if p.exists()}}
    (RESULTS / f"simulation-{robot}.json").write_text(json.dumps(record, indent=2))
    print(json.dumps(record, indent=2))
    if not passed:
        print("\n".join(line for line in content.splitlines() if "Exception" in line or "error" in line.lower()))
    return 0 if passed else 1


def integration():
    source = ROOT / "builds/windows"
    if not (source / "RobotHub.exe").exists():
        raise RuntimeError("Build first: python tools/task.py build windows")
    RESULTS.mkdir(exist_ok=True)
    log = RESULTS / "integration.log"
    log.unlink(missing_ok=True)
    # Run a copy outside the checkout, with neither source assets nor SDK services beside it.
    with packaged_workspace(prefix="robot-hub-integration-") as directory:
        copied = Path(directory) / "app"
        shutil.copytree(source, copied)
        command = [str(copied / "RobotHub.exe"), "--integration-smoke", "-logFile", str(log)]
        result = subprocess.run(command, cwd=copied, timeout=120)
        content = log.read_text(errors="replace") if log.exists() else ""
        passed = result.returncode == 0 and all(marker in content for marker in
            ("HUB_INTEGRATION_PASS", "HUB_LIFECYCLE_PASS"))
        shutdown_log = RESULTS / "shutdown.log"
        captures = [RESULTS / "shutdown-blocked.png", RESULTS / "shutdown-recovered.png"]
        for path in [shutdown_log, *captures]: path.unlink(missing_ok=True)
        shutdown_command = [str(copied / "RobotHub.exe"), "--shutdown-smoke",
                            "--capture-dir", str(RESULTS), "-logFile", str(shutdown_log)]
        shutdown = subprocess.run(shutdown_command, cwd=copied, timeout=60)
        shutdown_content = shutdown_log.read_text(errors="replace") if shutdown_log.exists() else ""
        passed = passed and shutdown.returncode == 0 and "HUB_SHUTDOWN_PASS" in shutdown_content and all(p.exists() for p in captures)
        bridge_log = RESULTS / "bridge.log"
        bridge_log.unlink(missing_ok=True)
        bridge_command = [str(copied / "RobotHub.exe"), "--bridge-smoke", "--bridge-python", sys.executable,
                          "-logFile", str(bridge_log)]
        bridge = subprocess.run(bridge_command, cwd=copied, timeout=60)
        bridge_content = bridge_log.read_text(errors="replace") if bridge_log.exists() else ""
        passed = passed and bridge.returncode == 0 and "HUB_BRIDGE_PASS" in bridge_content
        record = {"command": command, "passed": passed, "exit_code": result.returncode,
                  "bridge_command": bridge_command, "bridge_exit_code": bridge.returncode,
                  "shutdown_command": shutdown_command, "shutdown_exit_code": shutdown.returncode,
                  "captures": {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in captures if p.exists()},
                  "backend": "simulated", "scope": "packaged session lifecycle; no SDK/audio/model services",
                  "artifact_sha256": json.loads((source / "artifact.json").read_text())["sha256"]}
        (RESULTS / "integration.json").write_text(json.dumps(record, indent=2))
        print(json.dumps(record, indent=2))
        if not passed: print(content[-2000:] + shutdown_content[-2000:] + bridge_content[-4000:])
        return 0 if passed else 1


def credentials():
    source = ROOT / "builds/windows"
    RESULTS.mkdir(exist_ok=True)
    records = []
    with packaged_workspace(prefix="robot-hub-credentials-") as directory:
        storage = Path(directory)
        copied = storage / "copied-app"
        shutil.copytree(source, copied)
        for stage in ("save", "reload", "remove", "absent"):
            # Reload from a relocated full build, after the preceding process has exited.
            exe = (source if stage == "save" else copied) / "RobotHub.exe"
            log = RESULTS / f"credentials-{stage}.log"
            log.unlink(missing_ok=True)
            command = [str(exe), "--credentials-smoke", "--credentials-stage", stage,
                       "--test-settings-root", str(storage), "-logFile", str(log)]
            result = subprocess.run(command, cwd=exe.parent, timeout=90)
            content = log.read_text(errors="replace") if log.exists() else ""
            secrets = (b"robot-hub-offline-dummy-credential", b"robot-hub-offline-replacement")
            checked = [log, *storage.glob("Secrets/*"), *storage.glob("preferences*.json")]
            plaintext = any(secret in p.read_bytes() or secret.decode().encode("utf-16-le") in p.read_bytes()
                            for p in checked if p.is_file() for secret in secrets)
            passed = result.returncode == 0 and f"HUB_CREDENTIAL_STAGE_PASS: {stage}" in content and not plaintext
            records.append({"stage": stage, "passed": passed, "exit_code": result.returncode,
                            "no_plaintext_in_store_preferences_or_log": not plaintext})
            if not passed:
                print("Credential stage failed:", stage)
                break
    record = {"passed": len(records) == 4 and all(r["passed"] for r in records), "stages": records,
              "artifact_sha256": json.loads((source / "artifact.json").read_text())["sha256"],
              "scope": "isolated dummy credentials; four separate processes; relocated build; no network or physical robot"}
    (RESULTS / "credentials.json").write_text(json.dumps(record, indent=2))
    print(json.dumps(record, indent=2))
    return 0 if record["passed"] else 1


def hardware():
    """Relocated process-double acceptance. No SDK imports, credentials or robot endpoints."""
    source = ROOT / "builds/windows"
    artifact = json.loads((source / "artifact.json").read_text())["sha256"]
    RESULTS.mkdir(exist_ok=True)
    log = RESULTS / "hardware.log"
    log.unlink(missing_ok=True)
    with packaged_workspace(prefix="robot-hub-hardware-") as directory:
        copied = Path(directory) / "app"
        shutil.copytree(source, copied)
        command = [str(copied / "RobotHub.exe"), "--hardware-smoke", "--bridge-python", sys.executable,
                   "--capture-dir", str(RESULTS),
                   "-logFile", str(log)]
        try:
            result = subprocess.run(command, cwd=copied, timeout=180)
            exit_code = result.returncode
        except subprocess.TimeoutExpired:
            exit_code = None
        content = log.read_text(errors="replace") if log.exists() else ""
        cases = [line.split("HUB_HARDWARE_CASE_PASS: ", 1)[1] for line in content.splitlines()
                 if line.startswith("HUB_HARDWARE_CASE_PASS: ")]
        expected_cases = [f"{robot}/{mode}" for robot in ("reachy", "spot")
                          for mode in ("readonly", "normal", "delayed", "stale", "crash", "release-failure", "production-refusal")]
        expected_cases.extend(f"spot/{mode}" for mode in
                              ("startup-failure", "startup-legacy-rejection", "startup-delayed", "power-on", "power-stop", "stand-only", "pitch-gate", "lease-loss"))
        record = {"command": command, "exit_code": exit_code, "cases": cases,
                  "expected_cases": expected_cases,
                  "missing_cases": sorted(set(expected_cases) - set(cases)),
                  "unexpected_cases": sorted(set(cases) - set(expected_cases)),
                  "passed": exit_code == 0 and "HUB_HARDWARE_PASS:" in content
                            and len(cases) == len(expected_cases) and set(cases) == set(expected_cases),
                  "artifact_sha256": artifact,
                  "scope": "relocated hardware transport doubles; no robot, SDK or network; not H1/H2"}
        (RESULTS / "hardware.json").write_text(json.dumps(record, indent=2))
        print(json.dumps(record, indent=2))
        if not record["passed"]:
            print(content[-6000:])
        return 0 if record["passed"] else 1


def ethernet(bridge_python):
    """Packaged real bridge/network selection with injected Ethernet/SDK doubles."""
    runtime = Path(bridge_python) if bridge_python else ROOT / "test-results/spot-sdk-setup/venv/Scripts/python.exe"
    if not runtime.is_file(): raise RuntimeError("Prepare the pinned Spot SDK test runtime or pass --bridge-python.")
    source = ROOT / "builds/windows"
    log = RESULTS / "ethernet.log"
    log.unlink(missing_ok=True)
    with packaged_workspace(prefix="robot-hub-ethernet-") as directory:
        copied = Path(directory) / "app"
        shutil.copytree(source, copied)
        command = [str(copied / "RobotHub.exe"), "--ethernet-smoke", "--bridge-python", str(runtime.resolve()), "-logFile", str(log)]
        result = subprocess.run(command, cwd=copied, timeout=180)
        content = log.read_text(errors="replace") if log.exists() else ""
        cases = [line.split("HUB_ETHERNET_CASE_PASS: ",1)[1] for line in content.splitlines() if line.startswith("HUB_ETHERNET_CASE_PASS: ")]
        record = {"command":command,"exit_code":result.returncode,"cases":cases,
                  "passed":result.returncode==0 and len(set(cases))==len(cases)==14 and "HUB_ETHERNET_PASS:" in content,
                  "artifact_sha256":json.loads((source / "artifact.json").read_text())["sha256"],
                  "scope":"real managed bridge transport with Ethernet/SDK doubles; sockets disabled; no physical cable/robot pass"}
        (RESULTS / "ethernet.json").write_text(json.dumps(record,indent=2))
        print(json.dumps(record,indent=2))
        if not record["passed"]: print(content[-5000:])
        return 0 if record["passed"] else 1


def manual(bridge_python):
    """Packaged operator utility; real bridge with denied networking and synthetic SDK."""
    runtime=Path(bridge_python) if bridge_python else ROOT / "test-results/spot-sdk-setup/venv/Scripts/python.exe"
    if not runtime.is_file(): raise RuntimeError("Prepare the pinned Spot SDK test runtime.")
    source=ROOT / "builds/windows"
    log=RESULTS / "manual.log"
    dance_capture=RESULTS / "manual-dance.png"
    log.unlink(missing_ok=True)
    dance_capture.unlink(missing_ok=True)
    with packaged_workspace(prefix="robot-hub-manual-") as directory:
        copied=Path(directory)/"app"
        shutil.copytree(source,copied)
        command=[str(copied/"RobotHub.exe"),"--manual-smoke","--bridge-python",str(runtime.resolve()),"--capture-dir",str(RESULTS),"-logFile",str(log)]
        result=subprocess.run(command,cwd=copied,timeout=90)
        content=log.read_text(errors="replace") if log.exists() else ""
        cases=[line.split("HUB_MANUAL_CASE_PASS: ",1)[1] for line in content.splitlines() if line.startswith("HUB_MANUAL_CASE_PASS: ")]
        record={"command":command,"exit_code":result.returncode,"cases":cases,
                "passed":result.returncode==0 and len(cases)==7 and "HUB_MANUAL_PASS:" in content and dance_capture.is_file(),
                "artifact_sha256":json.loads((source/"artifact.json").read_text())["sha256"],
                "scope":"manual utility simulation, inputs and dance lifecycle with SDK doubles; physical tests pending"}
        (RESULTS/"manual.json").write_text(json.dumps(record,indent=2))
        print(json.dumps(record,indent=2))
        if not record["passed"]:print(content[-6000:])
        return 0 if record["passed"] else 1


def trainer(bridge_python):
    """Relocated Unity + real trainer bridges + pinned SDK doubles; sockets disabled."""
    runtime = Path(bridge_python) if bridge_python else ROOT / "test-results/spot-sdk-setup/venv/Scripts/python.exe"
    if not runtime.is_file():
        raise RuntimeError("Prepare the pinned Spot SDK runtime, then pass --bridge-python <absolute-python.exe>.")
    source = ROOT / "builds/windows"
    log = RESULTS / "trainer.log"
    log.unlink(missing_ok=True)
    with packaged_workspace(prefix="robot-hub-trainer-") as directory:
        copied = Path(directory) / "app"
        shutil.copytree(source, copied)
        command = [str(copied / "RobotHub.exe"), "--trainer-smoke", "--bridge-python", str(runtime.resolve()),
                   "--capture-dir", str(RESULTS), "-logFile", str(log)]
        result = subprocess.run(command, cwd=copied, timeout=300)
        content = log.read_text(errors="replace") if log.exists() else ""
        cases = [line.split("HUB_P09_CASE_PASS: ", 1)[1] for line in content.splitlines() if line.startswith("HUB_P09_CASE_PASS: ")]
        record = {"command": command, "passed": result.returncode == 0 and "HUB_P09_PACKAGED_PASS:" in content and len(cases) == 12,
                  "exit_code": result.returncode, "cases": cases,
                  "artifact_sha256": json.loads((source / "artifact.json").read_text())["sha256"],
                  "scope": "real Unity/bridge trainer lifecycle with SDK and audio doubles, sockets disabled"}
        (RESULTS / "trainer.json").write_text(json.dumps(record, indent=2))
        print(json.dumps(record, indent=2))
        if not record["passed"]:
            print(content[-6000:])
        return 0 if record["passed"] else 1


def live_acceptance(review=False, robot=None):
    """Explicit network test; Unity alone loads the saved DPAPI credential."""
    source = ROOT / "builds/windows"
    RESULTS.mkdir(exist_ok=True)
    log = RESULTS / "live-acceptance.log"
    log.unlink(missing_ok=True)
    command = [str(source / "RobotHub.exe"), "--live-acceptance", "--capture-dir", str(RESULTS), "-logFile", str(log)]
    if robot:
        command.extend(("--robot", robot))
    if review:
        (RESULTS / "live-synthetic-review.json").unlink(missing_ok=True)
        command.append("--review-synthetic")
    print("Running explicit OpenAI acceptance with saved in-app credential; synthetic text, simulation only.", flush=True)
    result = subprocess.run(command, cwd=source, timeout=900)
    content = log.read_text(errors="replace") if log.exists() else ""
    cases = [json.loads(line.split("HUB_LIVE_CASE: ", 1)[1]) for line in content.splitlines()
             if line.startswith("HUB_LIVE_CASE: ")]
    record = {"passed": result.returncode == 0 and "HUB_LIVE_PASS:" in content,
              "exit_code": result.returncode, "command": command, "cases": cases,
              "time": time.strftime("%Y-%m-%dT%H:%M:%S%z"),
              "artifact_sha256": json.loads((source / "artifact.json").read_text())["sha256"],
              "scope": f"explicit live provider; synthetic text; {robot or 'both robots'} in simulation; no audio/hardware; no settings writes"}
    (RESULTS / "live-acceptance.json").write_text(json.dumps(record, indent=2))
    print(json.dumps(record, indent=2))
    return 0 if record["passed"] else 1


def audio_diagnostics():
    """Four fixed synthetic speech requests; no playback, microphone or robot session."""
    source = ROOT / "builds/windows"
    RESULTS.mkdir(exist_ok=True)
    log = RESULTS / "audio-diagnostics.log"
    log.unlink(missing_ok=True)
    command = [str(source / "RobotHub.exe"), "--audio-diagnostics", "-logFile", str(log)]
    result = subprocess.run(command, cwd=source, timeout=180)
    content = log.read_text(errors="replace") if log.exists() else ""
    traces = [json.loads(line[line.index("{"):]) for line in content.splitlines()
              if line.startswith("HUB_AUDIO_DIAGNOSTIC: ")]
    record = {"passed": result.returncode == 0 and len(traces) == 4 and
              all(t["phase"] == "complete" and t["failure"] == "none" for t in traces),
              "exit_code": result.returncode, "command": command, "requests": traces,
              "artifact_sha256": json.loads((source / "artifact.json").read_text())["sha256"],
              "scope": "fixed synthetic input/announcement generation; no playback/microphone/session"}
    (RESULTS / "audio-diagnostics.json").write_text(json.dumps(record, indent=2))
    print(json.dumps(record, indent=2))
    return 0 if record["passed"] else 1


def speech_acceptance():
    """Explicit cloud calls and speaker playback; never activates a microphone."""
    source = ROOT / "builds/windows"
    before = json.loads((source / "artifact.json").read_text())["sha256"]
    RESULTS.mkdir(exist_ok=True)
    log = RESULTS / "speech-acceptance.log"
    log.unlink(missing_ok=True)
    command = [str(source / "RobotHub.exe"), "--speech-acceptance", "--capture-dir", str(RESULTS), "-logFile", str(log)]
    print("Running synthetic cloud speech acceptance; no microphone capture.", flush=True)
    result = subprocess.run(command, cwd=source, timeout=600)
    content = log.read_text(errors="replace") if log.exists() else ""
    cases = [json.loads(line.split("HUB_AUDIO_CASE: ", 1)[1]) for line in content.splitlines() if line.startswith("HUB_AUDIO_CASE: ")]
    after = json.loads((source / "artifact.json").read_text())["sha256"]
    record = {"passed": result.returncode == 0 and "HUB_AUDIO_PASS:" in content and before == after,
              "exit_code": result.returncode, "cases": cases, "command": command,
              "artifact_sha256": before, "artifact_unchanged": before == after,
              "time": time.strftime("%Y-%m-%dT%H:%M:%S%z"),
              "scope": "synthetic TTS to STT to model to simulated action and selected Windows WASAPI playback; no microphone or human acoustic acceptance"}
    (RESULTS / "speech-acceptance.json").write_text(json.dumps(record, indent=2))
    print(json.dumps(record, indent=2))
    return 0 if record["passed"] else 1


def output_smoke():
    """Explicit Windows endpoint integration; silent PCM, no cloud or recording."""
    source = ROOT / "builds/windows"
    artifact = json.loads((source / "artifact.json").read_text())["sha256"]
    log = RESULTS / "output-smoke.log"
    log.unlink(missing_ok=True)
    command = [str(source / "RobotHub.exe"), "--output-smoke", "-logFile", str(log)]
    result = subprocess.run(command, cwd=source, timeout=90)
    content = log.read_text(errors="replace") if log.exists() else ""
    summary = [line for line in content.splitlines() if line.startswith("HUB_OUTPUT_")]
    record = {"passed": result.returncode == 0 and "HUB_OUTPUT_PASS:" in content,
              "exit_code": result.returncode, "command": command, "summary": summary,
              "artifact_sha256": artifact, "time": time.strftime("%Y-%m-%dT%H:%M:%S%z"),
              "scope": "silent PCM completion/cancellation on active Windows render endpoints, including the selected default; no audible/microphone qualification"}
    (RESULTS / "output-smoke.json").write_text(json.dumps(record, indent=2))
    print(json.dumps(record, indent=2))
    return 0 if record["passed"] else 1


def input_smoke():
    """Explicit actual Windows default microphone capture; RAM-only discard, no cloud."""
    source = ROOT / "builds/windows"
    RESULTS.mkdir(exist_ok=True)
    log = RESULTS / "input-smoke.log"
    log.unlink(missing_ok=True)
    command = [str(source / "RobotHub.exe"), "--input-smoke", "-logFile", str(log)]
    result = subprocess.run(command, cwd=source, timeout=30)
    content = log.read_text(errors="replace") if log.exists() else ""
    passed = result.returncode == 0 and "HUB_INPUT_PASS:" in content
    record = {"command": command, "exit_code": result.returncode, "passed": passed,
              "artifact_sha256": json.loads((source / "artifact.json").read_text())["sha256"],
              "scope": "actual Windows Multimedia default input capture/reopen/stop; no sample/WAV retention, cloud, robot or acoustic recognition acceptance"}
    (RESULTS / "input-smoke.json").write_text(json.dumps(record, indent=2))
    print(json.dumps(record, indent=2))
    if not passed:
        print("\n".join(line for line in content.splitlines() if "HUB_INPUT" in line or "Exception" in line))
    return 0 if passed else 1


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="command", required=True)
    sub.add_parser("doctor")
    sub.add_parser("status")
    tests = sub.add_parser("test")
    tests.add_argument("suite", choices=["fast", "integration", "simulation", "credentials", "hardware", "trainer", "ethernet", "manual"])
    tests.add_argument("--intentional-failure", action="store_true")
    tests.add_argument("--robot", choices=["reachy", "spot"])
    tests.add_argument("--app")
    tests.add_argument("--bridge-python")
    build = sub.add_parser("build")
    build.add_argument("target", choices=["windows"])
    sub.add_parser("smoke")
    sub.add_parser("launch")
    sub.add_parser("output-smoke", help="Windows output endpoint playback/cancellation; silent PCM, no cloud")
    sub.add_parser("input-smoke", help="Explicit real default microphone capture/reopen/stop; RAM-only discard, no cloud")
    sub.add_parser("speech-acceptance", help="Explicit synthetic cloud audio/playback test; no microphone capture")
    sub.add_parser("audio-diagnostics", help="Explicit fixed cloud TTS phase timings; no playback or microphone")
    live = sub.add_parser("live-acceptance", help="Explicit OpenAI requests using the saved in-app key; simulation only")
    live.add_argument("--review", action="store_true", help="Save fixed synthetic test replies locally for semantic review; never normal conversations")
    live.add_argument("--robot", choices=["reachy", "spot"], help="Limit the review to one robot's simulator")
    args = parser.parse_args()
    if args.command == "doctor": return doctor()
    if args.command == "output-smoke": return output_smoke()
    if args.command == "input-smoke": return input_smoke()
    if args.command == "speech-acceptance": return speech_acceptance()
    if args.command == "audio-diagnostics": return audio_diagnostics()
    if args.command == "live-acceptance": return live_acceptance(args.review, args.robot)
    if args.command == "status":
        sys.stdout.reconfigure(encoding="utf-8")
        print((ROOT / "docs/status/CURRENT.md").read_text(encoding="utf-8")); return 0
    if args.command == "test":
        if args.suite == "manual": return manual(args.bridge_python)
        if args.suite == "ethernet": return ethernet(args.bridge_python)
        if args.suite == "trainer": return trainer(args.bridge_python)
        if args.suite == "hardware": return hardware()
        if args.suite == "credentials": return credentials()
        if args.suite == "simulation": return simulation(args.robot, args.app)
        if args.suite == "integration": return integration()
        return run_unity("RobotHub.Editor.HubTasks.Test", "intentional-failure" if args.intentional_failure else "fast",
                         ["--intentional-failure"] if args.intentional_failure else [])
    if args.command == "build": return run_unity("RobotHub.Editor.HubTasks.Build", "build")
    if args.command == "smoke": return smoke()
    exe = ROOT / "builds/windows/RobotHub.exe"
    if not exe.exists(): raise RuntimeError("Build first: python tools/task.py build windows")
    subprocess.Popen([str(exe)], cwd=exe.parent)
    return 0


if __name__ == "__main__":
    try:
        sys.exit(main())
    except (OSError, RuntimeError, subprocess.TimeoutExpired) as error:
        print(f"ERROR: {error}", file=sys.stderr)
        sys.exit(1)
