using System;
using System.Collections;
using UnityEngine;

namespace RobotHub
{
    public sealed partial class HubShell
    {
        IEnumerator OutputSmoke()
        {
            // Explicit packaged Windows integration: silent PCM only, no capture/cloud/settings edits.
            int tested=0,unavailable=0;
            bool defaultTested=false;
            using(var output=new WindowsSpeechOutput())
            {
                output.Refresh();
                if(output.Devices.Length==0 || output.SelectedId==null) throw new Exception("No Windows render endpoint.");
                string defaultId=output.SelectedId;
                foreach(var device in output.Devices)
                {
                    output.Select(device.Id);
                    if(!output.Available) { unavailable++; continue; }
                    var done=output.Play(new byte[SpeechPcm.Rate]);
                    float began=Time.realtimeSinceStartup;
                    while(!done.IsCompleted && Time.realtimeSinceStartup-began<5) yield return null;
                    if(!done.IsCompleted || done.IsCanceled || done.IsFaulted || Time.realtimeSinceStartup-began<.35f)
                        throw new Exception("Selected endpoint did not finish silent PCM normally.");
                    output.Stop();
                    var cancelled=output.Play(new byte[SpeechPcm.Rate*4]);
                    yield return null;
                    output.Stop();
                    if(!cancelled.IsCanceled) throw new Exception("Output stop did not cancel playback.");
                    yield return null; // deliver any late event before selecting another endpoint
                    tested++;
                    if(device.Id==defaultId) defaultTested=true;
                }
            }
            if(!defaultTested) throw new Exception("Default Windows output was not tested.");
            Debug.Log("HUB_OUTPUT_PASS: selected Windows WASAPI endpoints="+tested+"; default completed/cancelled; unavailable skipped="+unavailable+"; silent PCM only.");
        }
    }
}
