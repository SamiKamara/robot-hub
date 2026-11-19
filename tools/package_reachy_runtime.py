"""Stage the pinned, relocatable Reachy SDK runtime for the Windows player."""
import hashlib
from pathlib import Path
import shutil
import subprocess
import sys
import tempfile
import urllib.request
from zipfile import ZipFile


ROOT = Path(__file__).resolve().parents[1]
PYTHON_URL = "https://www.python.org/ftp/python/3.14.3/python-3.14.3-embed-amd64.zip"
PYTHON_SHA256 = "ad4961a479dedbeb7c7d113253f8db1b1935586b73c27488712beec4f2c894e6"
REQUIREMENTS = ROOT / "bridges/requirements-reachy.txt"


def check(runtime):
    subprocess.run([str(runtime / "python.exe"), "-B", "-c",
                    "import grpc; import google.protobuf; import paramiko; from reachy_sdk_api import joint_pb2_grpc, config_pb2_grpc"],
                   check=True, timeout=30)


def package(destination):
    if sys.platform != "win32" or sys.version_info[:2] != (3, 14):
        raise RuntimeError("Use Windows x64 CPython 3.14 to package the Reachy runtime.")
    cache = ROOT / "builds" / "reachy-runtime-cache"
    paths = "python314.zip\n.\npackages\n..\n"
    key = hashlib.sha256(REQUIREMENTS.read_bytes() + (PYTHON_SHA256 + paths).encode()).hexdigest()[:16]
    runtime = cache / key
    cache.mkdir(exist_ok=True)
    if not runtime.is_dir():
        with tempfile.TemporaryDirectory(prefix="stage-", dir=cache) as stage:
            stage = Path(stage)
            with urllib.request.urlopen(PYTHON_URL, timeout=45) as source:
                archive = source.read()
            if hashlib.sha256(archive).hexdigest() != PYTHON_SHA256:
                raise RuntimeError("CPython embeddable archive hash mismatch.")
            bundle = stage / "runtime"
            bundle.mkdir()
            path = stage / "python.zip"
            path.write_bytes(archive)
            with ZipFile(path) as package_zip:
                package_zip.extractall(bundle)
            subprocess.run([sys.executable, "-m", "pip", "--disable-pip-version-check", "install",
                            "--require-hashes", "--only-binary=:all:", "--no-compile", "--target",
                            str(bundle / "packages"), "-r", str(REQUIREMENTS)], check=True, timeout=180)
            (bundle / "python314._pth").write_text(paths, encoding="ascii")
            check(bundle)
            bundle.rename(runtime)

    # The versioned cache is independent of the installed build. Preserve the
    # old working runtime until its complete replacement has passed import checks.
    with tempfile.TemporaryDirectory(prefix="reachy-runtime-", dir=destination.parent) as stage:
        staged = Path(stage) / "runtime"
        shutil.copytree(runtime, staged)
        check(staged)
        previous = Path(stage) / "previous"
        if destination.exists():
            destination.rename(previous)
        try:
            staged.rename(destination)
        except OSError:
            if previous.exists():
                previous.rename(destination)
            raise
    subprocess.run([str(destination / "python.exe"), "-B", "-c", "import reachy_bridge, reachy_trainer, reachy_audio"],
                   check=True, timeout=30)
