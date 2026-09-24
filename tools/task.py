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

ROOT = Path(__file__).resolve().parents[1]
PROJECT = ROOT / "unity"
RESULTS = ROOT / "test-results"
VERSION = "2022.3.62f3"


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
        "reachy_grpc": "not imported; not needed by shell",
        "spot_sdk": "not installed by this project; not needed by shell",
        "robot_identity": "unconfirmed for both robots", "cloud_audio": "not implemented"}}, indent=2))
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
    captures = [RESULTS / f"{robot}-{stage}.png" for stage in ("initial", "moving", "stopped", "completed", "dialogue")]
    if robot == "spot": captures.append(RESULTS / "spot-body.png")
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
    with tempfile.TemporaryDirectory(prefix="robot-hub-integration-") as directory:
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
    with tempfile.TemporaryDirectory(prefix="robot-hub-credentials-") as directory:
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


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    sub = parser.add_subparsers(dest="command", required=True)
    sub.add_parser("doctor")
    sub.add_parser("status")
    tests = sub.add_parser("test")
    tests.add_argument("suite", choices=["fast", "integration", "simulation", "credentials"])
    tests.add_argument("--intentional-failure", action="store_true")
    tests.add_argument("--robot", choices=["reachy", "spot"])
    tests.add_argument("--app")
    build = sub.add_parser("build")
    build.add_argument("target", choices=["windows"])
    sub.add_parser("smoke")
    sub.add_parser("launch")
    args = parser.parse_args()
    if args.command == "doctor": return doctor()
    if args.command == "status":
        print((ROOT / "docs/status/CURRENT.md").read_text(encoding="utf-8")); return 0
    if args.command == "test":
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
