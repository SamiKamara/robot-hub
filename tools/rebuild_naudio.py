"""Rebuild the pinned, narrowly modified NAudio.Wasapi dependency (requires .NET SDK).

Normal Unity builds use the vendored DLL. This maintenance command downloads the
hash-pinned upstream source, applies the recorded Mono format-pointer fix and
rebuilds only the Windows audio library. No installed project/runtime is modified.
"""
import hashlib
import io
import json
from pathlib import Path
import shutil
import subprocess
import tempfile
import urllib.request
import zipfile

ROOT = Path(__file__).resolve().parents[1]
VENDOR = ROOT / "unity/Assets/RobotHub/ThirdParty/NAudio"


def main():
    records = json.loads((VENDOR / "provenance.json").read_text())
    record = records[1]
    assert hashlib.sha256((VENDOR / (records[0]["package"] + ".dll")).read_bytes()).hexdigest() == records[0]["dll_sha256"]
    source = urllib.request.urlopen(record["source_url"], timeout=60).read()
    assert hashlib.sha256(source).hexdigest() == record["source_sha256"]
    with tempfile.TemporaryDirectory(prefix="robot-hub-naudio-") as directory:
        work = Path(directory)
        archive = zipfile.ZipFile(io.BytesIO(source))
        prefix = "NAudio-2.2.1/NAudio.Wasapi/"
        for name in archive.namelist():
            if name.startswith(prefix) and name.endswith(".cs"):
                relative = Path(name[len(prefix):])
                assert not relative.is_absolute() and ".." not in relative.parts
                path = work / relative
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_bytes(archive.read(name))
        path = work / "CoreAudioApi/Interfaces/IAudioClient.cs"
        text = path.read_text(encoding="utf-8-sig")
        assert "[In] WaveFormat pFormat," in text
        path.write_text(text.replace("[In] WaveFormat pFormat,", "IntPtr pFormat,", 1), encoding="utf-8")
        path = work / "CoreAudioApi/AudioClient.cs"
        text = path.read_text(encoding="utf-8-sig")
        before = "int hresult = audioClientInterface.Initialize(shareMode, streamFlags, bufferDuration, periodicity, waveFormat, ref audioSessionGuid);\n            Marshal.ThrowExceptionForHR(hresult);"
        after = """IntPtr format = WaveFormat.MarshalToPtr(waveFormat);
            try
            {
                int hresult = audioClientInterface.Initialize(shareMode, streamFlags, bufferDuration, periodicity, format, ref audioSessionGuid);
                Marshal.ThrowExceptionForHR(hresult);
            }
            finally { Marshal.FreeHGlobal(format); }"""
        assert before in text
        path.write_text(text.replace(before, after), encoding="utf-8")
        shutil.copy2(VENDOR / "NAudio.Core.dll", work / "NAudio.Core.dll")
        project = work / "RobotHub.NAudio.csproj"
        project.write_text('''<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>netstandard2.0</TargetFramework>
    <AssemblyName>NAudio.Wasapi</AssemblyName>
    <Version>2.2.1-robothub.1</Version>
    <AssemblyVersion>2.2.1.0</AssemblyVersion>
    <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
    <Deterministic>true</Deterministic>
    <PathMap>$(MSBuildProjectDirectory)=/naudio</PathMap>
  </PropertyGroup>
  <ItemGroup><Reference Include="NAudio.Core"><HintPath>NAudio.Core.dll</HintPath></Reference></ItemGroup>
</Project>''', encoding="utf-8")
        subprocess.run(["dotnet", "build", str(project), "-c", "Release", "--nologo", "-v", "quiet"], check=True)
        output = work / "bin/Release/netstandard2.0/NAudio.Wasapi.dll"
        shutil.copy2(output, VENDOR / "NAudio.Wasapi.dll")
        record["dll_sha256"] = hashlib.sha256(output.read_bytes()).hexdigest()
        record["assembly_version"] = "2.2.1.0"
        record["build_version"] = "2.2.1-robothub.1"
        (VENDOR / "provenance.json").write_text(json.dumps(records, indent=2) + "\n", encoding="utf-8")
    print("Rebuilt vendored NAudio.Wasapi; run the Unity build and output-smoke before promotion.")


if __name__ == "__main__":
    main()
