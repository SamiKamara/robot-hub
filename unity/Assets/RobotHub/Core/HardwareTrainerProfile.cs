using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace RobotHub.Hardware
{
    [Serializable] public sealed class HardwareTrainerProfile
    {
        public string configuration_json="",hardware_json="",review_digest="",accepted_digest="";
        public bool operator_trial=true;
        public string[] accepted_actions=Array.Empty<string>();
        [Serializable] sealed class Stations { public string mode; }
        [Serializable] sealed class Body { public bool allow_unknown_pushups; }
        [Serializable] sealed class Header { public int schema; public string robot,expected_version; public double freshness,timeout; public Stations stations; public Body body; public bool speech_gestures,reference_profile; }
        public bool UsesReachyReference {
            get { try { return JsonUtility.FromJson<Header>(configuration_json)?.reference_profile==true; } catch { return false; } }
        }
        public bool AllowsSpeechGestures {
            get {
                try {
                    var header=JsonUtility.FromJson<Header>(configuration_json);
                    return header?.robot=="reachy" && header.speech_gestures && (operator_trial ||
                        accepted_digest==review_digest && accepted_actions?.Contains("speech-gesture")==true);
                } catch { return false; }
            }
        }
        public bool FixedSpotStations {
            get { try { var h=JsonUtility.FromJson<Header>(configuration_json); return h?.robot=="spot" && h.stations?.mode=="native_fixed_40cm"; } catch { return false; } }
        }
        public bool AllowsUnknownPushupCells {
            get { try { return FixedSpotStations && operator_trial && JsonUtility.FromJson<Header>(configuration_json)?.body?.allow_unknown_pushups==true; } catch { return false; } }
        }
        public string ExpectedVersion => JsonUtility.FromJson<Header>(configuration_json).expected_version;
        public double Freshness => JsonUtility.FromJson<Header>(configuration_json).freshness;
        public double Timeout => JsonUtility.FromJson<Header>(configuration_json).timeout;
        static string Hash(string value)
        {
            using(var hash=SHA256.Create()) return string.Concat(hash.ComputeHash(Encoding.UTF8.GetBytes(value)).Select(b=>b.ToString("x2")));
        }
        public bool Matches(string robot,HardwareMotionProfile hardware,out string reason)
        {
            reason="Prepare and review this robot's trainer configuration once before starting.";
            if(string.IsNullOrEmpty(configuration_json) || configuration_json.Length>20000) return false;
            try {
                var header=JsonUtility.FromJson<Header>(configuration_json);
                if(header==null || header.schema!=1 || header.robot!=robot) return false;
                if(header.reference_profile && (robot!="reachy" || !operator_trial)) {
                    reason="Use a device-specific accepted profile for participant sessions.";
                    return false;
                }
                if(robot=="spot" && header.body?.allow_unknown_pushups==true && !operator_trial) {
                    reason="Turn off allow_unknown_pushups for participant mode.";
                    return false;
                }
            } catch { return false; }
            if(hardware_json!=JsonUtility.ToJson(hardware) || review_digest!=Hash(configuration_json+"\n"+hardware_json))
            { reason="Hardware identity, stop policy or trainer settings changed. Review the affected configuration."; return false; }
            if(!operator_trial && accepted_digest!=review_digest)
            { reason="Participant mode requires per-action H2 acceptance for this exact configuration."; return false; }
            reason=null; return true;
        }
        public void Review(HardwareMotionProfile hardware)
        {
            hardware_json=JsonUtility.ToJson(hardware);
            review_digest=Hash(configuration_json+"\n"+hardware_json);
            // Review never awards physical acceptance. Existing records match only unchanged content.
        }
    }
    public static class HardwareTrainerText
    {
        public static string Announcement(SessionContext context,string action,string exercise,string routine,int? count)
        {
            if(context.RobotId=="reachy") {
                if(action=="run_micro_break") return "I will demonstrate the prepared three-movement desk break. Each movement has its own instruction. You can pause, skip or stop.";
                if(action=="repeat_last") return "I will repeat the last exercise confirmed complete by the robot in this session.";
                var description=PreviewActionProfiles.Exercise(context,action=="demonstrate_exercise" ? exercise : action);
                if(description!=null) return "I will "+description.Description+" using the reviewed robot motion. You can watch, pause, skip or stop. I do not assess your movement.";
            }
            return "I will request "+action.Replace('-',' ')+(count.HasValue ? " ("+count.Value+")" : "")+" using the current verified robot state and layout. Each segment is announced before motion. You can pause, skip or stop.";
        }
    }
}
