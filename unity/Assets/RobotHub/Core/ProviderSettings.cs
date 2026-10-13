using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace RobotHub
{
    // Provider secrets are separate from hardware passwords. Never serialize credentials in preferences.
    public sealed class ProviderSettings
    {
        [Serializable] public sealed class Preference
        {
            public string scope;
            public bool live;
            public string model = "gpt-4o-mini";
        }
        [Serializable] sealed class Preferences
        {
            public int version = 1;
            public List<Preference> entries = new List<Preference>();
        }
        [Serializable] sealed class VoicePreference { public int version; public bool enabled; }
        readonly string root;
        readonly Func<bool> canChange;
        Preferences preferences = new Preferences();
        string credential;
        bool preferenceReadFailed;
        public bool VoiceEnabled { get; private set; }=true;
        public string VoiceStatus { get; private set; }="Voice starts automatically in ready OpenAI simulation sessions.";
        public string Status { get; private set; }
        public string PreferenceStatus { get; private set; }
        public bool HasKey => !string.IsNullOrEmpty(credential);
        internal string Credential => credential;
        internal string SecretPath => Path.Combine(root,"Secrets","openai.dpapi");
        public static string DefaultRoot => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"RobotHub");
        public ProviderSettings(string root, Func<bool> canChange)
        {
            this.root = root; this.canChange = canChange;
            Load();
        }
        static string Scope(SessionContext context) => context.RobotId+"/"+context.ApplicationId+"/"+context.Backend;
        public Preference For(SessionContext context)
        {
            var entry = preferences.entries.Find(p=>p.scope==Scope(context));
            return new Preference { scope=Scope(context), live=entry?.live ?? (HasKey && !preferenceReadFailed && context.Backend==Backend.Simulated), model=entry?.model ?? "gpt-4o-mini" };
        }
        public static bool ValidModel(string model) => !string.IsNullOrWhiteSpace(model) && model.Length<=120 &&
            model.All(c=>char.IsLetterOrDigit(c) || c=='-' || c=='_' || c=='.');
        static bool ValidKey(string key) => !string.IsNullOrWhiteSpace(key) && key.Length<=4096 && key.All(c=>c>32 && c<127);
        bool Editable()
        {
            if (canChange()) return true;
            Status="End the session or wait for the connection test before changing settings."; return false;
        }
        void Load()
        {
            credential=null;
            try
            {
                byte[] encrypted=File.ReadAllBytes(SecretPath);
                byte[] clear=WindowsCredentialProtection.Unprotect(encrypted);
                try { var value=Encoding.UTF8.GetString(clear); if(!ValidKey(value)) throw new CryptographicException(); credential=value; }
                finally { Array.Clear(clear,0,clear.Length); }
                Status="Saved key loaded on this Windows account. Connection not tested.";
            }
            catch(FileNotFoundException) { Status="No saved key. Local fixture is available."; }
            catch(DirectoryNotFoundException) { Status="No saved key. Local fixture is available."; }
            catch { Status="Saved key cannot be read or decrypted. Local fixture is available; replace or remove the saved key."; }
            try
            {
                var loaded=JsonUtility.FromJson<Preferences>(File.ReadAllText(Path.Combine(root,"preferences-v1.json")));
                if(loaded==null || loaded.version!=1 || loaded.entries==null || loaded.entries.Any(p=>p==null ||
                    string.IsNullOrEmpty(p.scope) || !ValidModel(p.model)) || loaded.entries.Select(p=>p.scope).Distinct().Count()!=loaded.entries.Count)
                    throw new FormatException();
                preferences=loaded;
            }
            catch(FileNotFoundException) { }
            catch(DirectoryNotFoundException) { }
            catch { preferenceReadFailed=true; PreferenceStatus="Preferences could not be loaded; using local fixture defaults."; }
            try
            {
                var loaded=JsonUtility.FromJson<VoicePreference>(File.ReadAllText(Path.Combine(root,"voice-v1.json")));
                if(loaded==null || loaded.version!=1) throw new FormatException();
                VoiceEnabled=loaded.enabled;
                VoiceStatus=VoiceEnabled ? "Automatic voice is on." : "Voice is off. This choice is saved for both trainers.";
            }
            catch(FileNotFoundException) { }
            catch(DirectoryNotFoundException) { }
            catch { VoiceEnabled=false; VoiceStatus="Voice preference could not be read. Voice is off; choose On to reset it."; }
        }
        // Turning voice off must remain available during a session or provider request.
        public bool SaveVoiceEnabled(bool enabled)
        {
            try
            {
                AtomicWrite(Path.Combine(root,"voice-v1.json"),Encoding.UTF8.GetBytes(JsonUtility.ToJson(new VoicePreference { version=1,enabled=enabled },true)));
                VoiceEnabled=enabled;
                VoiceStatus=enabled ? "Automatic voice is on." : "Voice is off. This choice is saved for both trainers.";
                return true;
            }
            catch { if(!enabled) VoiceEnabled=false; VoiceStatus="Voice choice could not be saved. Voice stays off for this session; retry saving later."; return false; }
        }
        internal static void AtomicWrite(string path,byte[] contents)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temporary=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                using(var file=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                { file.Write(contents,0,contents.Length); file.Flush(true); }
                // Replace is atomic on the target Windows filesystem. Never delete the old file first.
                if(File.Exists(path)) File.Replace(temporary,path,null);
                else File.Move(temporary,path);
            }
            finally { if(File.Exists(temporary)) File.Delete(temporary); }
        }
        public bool SaveKey(string value)
        {
            if(!Editable()) return false;
            if(!ValidKey(value)) { Status="Enter a nonempty API key without whitespace (maximum 4096 characters)."; return false; }
            byte[] clear=Encoding.UTF8.GetBytes(value);
            try
            {
                var encrypted=WindowsCredentialProtection.Protect(clear);
                AtomicWrite(SecretPath,encrypted);
                credential=value; Status="Key saved on this device. Connection not tested."; return true;
            }
            catch { Status="Key could not be saved. Any previous saved key is unchanged."; return false; }
            finally { Array.Clear(clear,0,clear.Length); }
        }
        public bool RemoveKey()
        {
            if(!Editable()) return false;
            try { File.Delete(SecretPath); }
            catch(DirectoryNotFoundException) { /* Already absent, including a fresh installation. */ }
            catch { Status="Key could not be removed. The previous key is still retained."; return false; }
            credential=null; Status="Saved key removed. Local fixture is available."; return true;
        }
        public bool SavePreference(SessionContext context,bool live,string model)
        {
            if(!Editable()) return false;
            if(!ValidModel(model)) { PreferenceStatus="Enter a valid model ID."; return false; }
            var next=new Preferences { entries=new List<Preference>(preferences.entries) };
            next.entries.RemoveAll(p=>p.scope==Scope(context));
            next.entries.Add(new Preference { scope=Scope(context),live=live,model=model });
            try
            {
                AtomicWrite(Path.Combine(root,"preferences-v1.json"),Encoding.UTF8.GetBytes(JsonUtility.ToJson(next,true)));
                preferences=next; PreferenceStatus="Provider and model saved for this robot/application/backend."; return true;
            }
            catch { PreferenceStatus="Preferences could not be saved; previous selection retained."; return false; }
        }
    }
}
