using System;
using System.Collections;
using UnityEngine;
using NAudio.CoreAudioApi;

namespace RobotHub
{
    public sealed partial class HubShell
    {
        // Runs only for the explicit --input-smoke acceptance flag wired by the
        // shell. Real microphone samples are counted/checked, then discarded;
        // no recording file, transcription, provider, robot or settings activity.
        IEnumerator InputSmoke()
        {
            WindowsAudioInputChecks.RunWindowsEnumeration();
            using(var enumerator=new MMDeviceEnumerator())
            using(var expected=enumerator.GetDefaultAudioEndpoint(DataFlow.Render,Role.Multimedia))
            using(var output=new WindowsSpeechOutput())
                if(output.SelectedId!=expected.ID) throw new InvalidOperationException("Windows default output did not resolve exactly.");
            int verified=0;
            using(var input=new WindowsAudioInput())
            {
                if(input.SelectedId==null || !input.Available)
                    throw new InvalidOperationException("Windows default microphone missing or muted.");
                for(int attempt=0;attempt<2;attempt++)
                {
                    if(input.SampleRate!=SpeechPcm.Rate || !input.Start())
                        throw new InvalidOperationException("Windows default microphone capture did not start.");
                    int samples=0; float began=Time.realtimeSinceStartup;
                    while(samples<SpeechPcm.Rate/4 && Time.realtimeSinceStartup-began<3)
                    {
                        input.Poll(); var current=input.Drain();
                        foreach(float sample in current)
                            if(float.IsNaN(sample) || float.IsInfinity(sample))
                                throw new InvalidOperationException("Microphone delivered a non-finite mono sample.");
                        samples+=current.Length;
                        if(!input.Capturing) throw new InvalidOperationException("Microphone stopped before sample verification.");
                        yield return null;
                    }
                    if(samples<SpeechPcm.Rate/4)
                        throw new InvalidOperationException("Microphone supplied insufficient normalized mono samples.");
                    input.Stop(); began=Time.realtimeSinceStartup;
                    while(input.Capturing && Time.realtimeSinceStartup-began<2)
                    { input.Poll(); yield return null; }
                    if(input.Capturing || input.Drain().Length!=0)
                        throw new InvalidOperationException("Microphone did not release or retained audio after stop.");
                    verified++;
                    yield return null; // deliver an old stopped callback before reopening
                }
            }
            Debug.Log("HUB_INPUT_PASS: exact Windows Multimedia default capture; mono 24k finite samples; capture/reopen/stop="+verified+"; audio discarded; no file or network.");
        }
    }
}
