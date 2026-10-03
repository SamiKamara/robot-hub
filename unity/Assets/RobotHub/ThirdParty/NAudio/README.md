# NAudio for Windows speech output

NAudio.Core 2.2.1 is the unchanged netstandard2.0 NuGet assembly. NAudio.Wasapi is
a **modified** build of the upstream v2.2.1 source, version 2.2.1-robothub.1.
The pin targets this Unity 2022.3 Mono application; it is not a claim that 2.2.1 is
the newest NAudio release. DLL/package/source hashes are in provenance.json.

The recorded mono-format-pointer.patch changes IAudioClient.Initialize's format
argument to IntPtr and explicitly allocates/frees WaveFormat's native structure.
The unmodified library returned AUDCLNT_E_UNSUPPORTED_FORMAT in the packaged
Unity player on all attempted formats, whereas .NET could initialize the same
endpoints. The pointer fix passed the packaged endpoint tests. No other upstream
audio behavior is changed. Use only the shared-mode path qualified here.

From robot-hub, `python tools/rebuild_naudio.py` reconstructs this assembly from
hash-pinned source using the .NET SDK and the pinned Core assembly. Normal Unity
builds use the vendored assemblies and require no NuGet download. Rebuild Windows
and run output-smoke and speech acceptance after any dependency change.

LICENSE.txt retains NAudio's MIT license and the WDL resampler notice. Both the
license and provenance are copied into each build's ThirdPartyNotices directory.
The new Robot Hub wrapper and explicit endpoint selection are thesis-project work;
NAudio/WDL are external dependencies, not original Robot Hub implementations.
