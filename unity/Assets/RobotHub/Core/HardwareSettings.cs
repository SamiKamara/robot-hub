using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace RobotHub.Hardware
{
    [Serializable] public sealed class HardwareMotionProfile
    {
        public string expected_version = "", expected_serial = "", joint = "", units = "", preset = "", expected_joint_fingerprint = "";
        public string sdk_version = "", estop_config_id = "", estop_endpoint_id = "", stop_mode = "", stand_preset = "stand";
        public string emergency_mode = "endpoint", external_stop_description = "";
        public double minimum, maximum, target, rate, timeout, freshness, tolerance, stop_velocity_tolerance;
        public double maximum_delta, stop_tolerance, stop_interval;
        public int stop_samples;
        public bool reviewed, stop_reviewed, identity_reviewed, estop_verified;
        public bool power_on_reviewed;
        public bool stand_only;
        public HardwareMotionProfile PrepareSpotPitchTrial()
        {
            var draft=JsonUtility.FromJson<HardwareMotionProfile>(JsonUtility.ToJson(this));
            const double degree=Math.PI/180;
            // Proposed H1 command/readback envelope, not calibrated mechanical limits.
            // The operator reviews this concrete draft before saving/connecting.
            draft.stand_only=false; draft.joint="body_pitch"; draft.units="rad";
            draft.preset="h1-pitch-2deg"; draft.stand_preset="stand";
            draft.minimum=-5*degree; draft.maximum=5*degree; draft.target=2*degree;
            draft.rate=.4*degree; draft.maximum_delta=5*degree; draft.tolerance=.5*degree;
            draft.reviewed=false;
            return draft;
        }
        public bool IsReviewed(out string reason)
        {
            reason = "Record the actual identity, joint/API units, reviewed bounds and stop procedure before motion.";
            if (!reviewed || !stop_reviewed || !identity_reviewed || string.IsNullOrWhiteSpace(expected_version) ||
                string.IsNullOrWhiteSpace(joint) || string.IsNullOrWhiteSpace(units) || string.IsNullOrWhiteSpace(preset)) return false;
            if (stand_only)
            {
                reason = "Stand-only trial requires actual robot/SDK identity, independent shutdown and positive monitoring/stop criteria.";
                if (joint!="body_pitch" || units!="rad" || preset!="stand" || stand_preset!="stand" ||
                    string.IsNullOrWhiteSpace(expected_serial) || string.IsNullOrWhiteSpace(sdk_version) || !estop_verified ||
                    stop_mode!="safe_power_off" || stop_samples<2 || stop_samples>100) return false;
                foreach(double value in new[]{timeout,freshness,stop_velocity_tolerance})
                    if(!HardwareProfile.Finite(value) || value<=0) return false;
                if(emergency_mode=="external")
                { if(string.IsNullOrWhiteSpace(external_stop_description)) return false; }
                else if(emergency_mode!="endpoint" || string.IsNullOrWhiteSpace(estop_config_id) || string.IsNullOrWhiteSpace(estop_endpoint_id)) return false;
                reason=null; return true;
            }
            foreach (double value in new[] { minimum, maximum, target, rate, timeout, freshness, tolerance })
                if (!HardwareProfile.Finite(value)) return false;
            if (minimum >= maximum || target < minimum || target > maximum || rate <= 0 || timeout <= 0 || freshness <= 0 || tolerance <= 0) return false;
            reason = null; return true;
        }
        public HardwareProfile ToGateProfile(SessionContext context)
        {
            if (!IsReviewed(out var reason)) throw new ArgumentException(reason);
            if(stand_only)
            {
                if(context.RobotId!="spot") throw new ArgumentException("Stand-only scope belongs to Spot.");
                // Geometric upright hemisphere only, not calibrated joint/motion limits.
                return new HardwareProfile(context.RobotId,context.ApplicationId,context.InstanceId,expected_version,
                    "stand",-Math.PI/2,Math.PI/2,0,timeout,freshness);
            }
            return new HardwareProfile(context.RobotId, context.ApplicationId, context.InstanceId, expected_version,
                preset, minimum, maximum, target, timeout, freshness);
        }
    }
    public interface IHardwareProvider
    {
        string BridgeScript { get; }
        bool RequiresCredentials { get; }
        bool RequiresControlAcquisition { get; }
    }
    [Serializable] public sealed class HardwareConnection
    {
        public string instance = "", host = "", python = "", username = "";
        public bool prefer_ethernet=true;
        public string ethernet_host="";
        public HardwareMotionProfile profile = new HardwareMotionProfile();
        public HardwareTrainerProfile trainer = new HardwareTrainerProfile();
        public Robots.Spot.ManualControlProfile manual = new Robots.Spot.ManualControlProfile();
        // Set only in an explicit trainer-start snapshot, never by browsing/diagnostic Connect.
        [NonSerialized] public string trainerWire;
        [NonSerialized] public HardwareNetworkPlan networkPlan;
    }
    public sealed class HardwareSettings
    {
        readonly string root;
        readonly Func<bool> editable;
        public string Status { get; private set; } = "Hardware profiles are local to this Windows account.";
        public HardwareSettings(string root, Func<bool> editable) { this.root = root; this.editable = editable; }
        string PathFor(string robot) => Path.Combine(root, "Hardware", robot + "-v1.json");
        string SecretFor(string robot) => Path.Combine(root, "Secrets", robot + "-hardware.dpapi");
        public HardwareConnection Load(string robot)
        {
            try
            {
                string json=File.ReadAllText(PathFor(robot));
                var value = JsonUtility.FromJson<HardwareConnection>(json);
                if (value == null || value.profile == null) throw new FormatException();
                // Older prepared profiles have no policy field. Upgrade their
                // startup preference in memory without changing calibrated bounds.
                if(!json.Contains("\"prefer_ethernet\"")) value.prefer_ethernet=true;
                if(value.ethernet_host==null) value.ethernet_host="";
                return value;
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            catch { Status = "Local hardware profile could not be read. Review settings before connecting."; }
            // Observed lab instance data, never a universal robot/network assumption.
            return new HardwareConnection { instance = robot + "-lab", host = robot == "reachy" ? "192.168.1.118" : "192.168.80.3" };
        }
        public bool Save(string robot, HardwareConnection value, string password)
        {
            if (!editable()) return false;
            try
            {
                if (!string.IsNullOrEmpty(password))
                {
                    byte[] bytes = Encoding.UTF8.GetBytes(password);
                    try { ProviderSettings.AtomicWrite(SecretFor(robot), WindowsCredentialProtection.Protect(bytes)); }
                    finally { Array.Clear(bytes, 0, bytes.Length); }
                }
                ProviderSettings.AtomicWrite(PathFor(robot), Encoding.UTF8.GetBytes(JsonUtility.ToJson(value, true)));
                Status = "Hardware settings saved locally. Saving does not connect."; return true;
            }
            catch { Status = "Hardware settings could not be saved."; return false; }
        }
        public string Password(string robot)
        {
            try
            {
                byte[] bytes = WindowsCredentialProtection.Unprotect(File.ReadAllBytes(SecretFor(robot)));
                try { return Encoding.UTF8.GetString(bytes); }
                finally { Array.Clear(bytes, 0, bytes.Length); }
            }
            catch { return ""; }
        }
        public bool RemovePassword(string robot)
        {
            if (!editable()) return false;
            try { File.Delete(SecretFor(robot)); Status = "Saved robot password removed."; return true; }
            catch (DirectoryNotFoundException) { return true; }
            catch { Status = "Saved robot password could not be removed."; return false; }
        }
    }
}
