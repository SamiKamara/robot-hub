using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace RobotHub
{
    public static class ProviderSettingsChecks
    {
        static void Check(bool value,string description) { if(!value) throw new Exception("Credential check failed: "+description); }
        public static void Run()
        {
            string root=Path.Combine(Path.GetTempPath(),"robot-hub-credentials-"+Guid.NewGuid().ToString("N"));
            bool idle=true;
            string first="dummy-"+Guid.NewGuid().ToString("N"), second="dummy-"+Guid.NewGuid().ToString("N");
            var reachy=new SessionContext("reachy","personal-trainer","test",Backend.Simulated);
            var spot=new SessionContext("spot","exercise-trainer","test",Backend.Simulated);
            try
            {
                var store=new ProviderSettings(root,()=>idle);
                Check(!store.HasKey && store.VoiceEnabled && !Directory.Exists(root),"missing store defaults voice on without writes");
                Check(store.RemoveKey() && !store.HasKey && !Directory.Exists(root),"removal is idempotent on a fresh installation");
                Check(!store.For(reachy).live && !store.For(spot).live,"fixture defaults");
                Check(store.SaveKey(first),"DPAPI save");
                Check(store.For(reachy).live && store.For(spot).live,"saved key enables unsaved simulation scopes");
                Check(store.SavePreference(spot,false,"test-model"),"explicit local selection save");
                Check(new ProviderSettings(root,()=>idle).Credential==first,"DPAPI round trip");
                Check(store.SavePreference(reachy,true,"test-model"),"scoped preference save");
                var loaded=new ProviderSettings(root,()=>idle);
                Check(loaded.For(reachy).live && loaded.For(reachy).model=="test-model" && !loaded.For(spot).live,"preferences isolated by module");
                Check(loaded.For(new SessionContext("reachy","personal-trainer","test",Backend.Hardware)).live,"prepared hardware trainer defaults live with a saved key; capture still requires readiness");
                var hardwareContext=new SessionContext("reachy","personal-trainer","test",Backend.Hardware);
                Check(loaded.SavePreference(hardwareContext,false,"test-model") &&
                    !new ProviderSettings(root,()=>idle).For(hardwareContext).live && loaded.For(reachy).live,
                    "explicit hardware Local fixture survives reload without changing simulation preference");
                Check(loaded.Credential==first,"same hub credential for both scopes");
                idle=false;
                Check(store.SaveVoiceEnabled(false) && !new ProviderSettings(root,()=>false).VoiceEnabled,"voice off persists and is available during requests");
                Check(store.SaveVoiceEnabled(true) && new ProviderSettings(root,()=>false).VoiceEnabled,"voice on persists");
                File.WriteAllText(Path.Combine(root,"voice-v1.json"),"invalid json");
                Check(!new ProviderSettings(root,()=>true).VoiceEnabled,"unreadable voice preference fails closed");
                Check(store.SaveVoiceEnabled(false),"explicit off repairs corrupt preference");
                Check(!store.SaveKey(second) && !store.RemoveKey() && !store.SavePreference(spot,true,"test-model"),"active session/request blocks mutations");
                Check(store.Credential==first,"blocked mutation preserved memory");
                idle=true;
                File.SetAttributes(store.SecretPath,FileAttributes.ReadOnly);
                Check(!store.SaveKey(second),"read-only replacement fails");
                Check(store.Credential==first && new ProviderSettings(root,()=>true).Credential==first,"failed replacement preserves disk and memory");
                Check(!store.RemoveKey() && store.HasKey,"failed removal retains key");
                File.SetAttributes(store.SecretPath,FileAttributes.Normal);
                using(var locked=new FileStream(store.SecretPath,FileMode.Open,FileAccess.ReadWrite,FileShare.None))
                    Check(!new ProviderSettings(root,()=>true).HasKey,"read failure fails closed");
                Check(store.SaveKey(second) && new ProviderSettings(root,()=>true).Credential==second,"atomic replacement reload");
                foreach(string file in Directory.GetFiles(root,"*",SearchOption.AllDirectories))
                {
                    byte[] bytes=File.ReadAllBytes(file);
                    foreach(var encoding in new[]{Encoding.UTF8,Encoding.Unicode})
                        Check(!encoding.GetString(bytes).Contains(first) && !encoding.GetString(bytes).Contains(second),"no plaintext secret on disk");
                }
                Check(Directory.GetFiles(root,"*.tmp",SearchOption.AllDirectories).Length==0,"no abandoned replacement files");
                byte[] encrypted=File.ReadAllBytes(store.SecretPath); encrypted[encrypted.Length-1]^=0xFF;
                File.WriteAllBytes(store.SecretPath,encrypted);
                var corrupt=new ProviderSettings(root,()=>true);
                Check(!corrupt.HasKey && File.ReadAllBytes(store.SecretPath).SequenceEqual(encrypted),"undecryptable store preserved");
                File.WriteAllText(store.SecretPath,"invalid blob");
                Check(!new ProviderSettings(root,()=>true).HasKey,"corrupt blob rejected");
                Check(corrupt.SaveKey(first) && corrupt.RemoveKey() && !corrupt.HasKey && !File.Exists(corrupt.SecretPath),"replace corrupt then remove disk and memory");
                Check(!new ProviderSettings(root,()=>true).HasKey,"removed key stays absent after restart");
                File.WriteAllText(Path.Combine(root,"preferences-v1.json"),"invalid json");
                Check(!new ProviderSettings(root,()=>true).For(reachy).live,"corrupt preferences use fixture");
                Check(!store.SaveKey("bad\nkey") && !store.SavePreference(reachy,true,"invalid model"),"input validation");
                Debug.Log("HUB_CREDENTIALS_PASS: native CurrentUser DPAPI, atomic replacement, removal, corruption/read-only/read failure, scoped preferences, mutation guard, no plaintext; dummy isolated storage only.");
            }
            finally
            {
                if(Directory.Exists(root))
                {
                    foreach(string file in Directory.GetFiles(root,"*",SearchOption.AllDirectories)) File.SetAttributes(file,FileAttributes.Normal);
                    Directory.Delete(root,true);
                }
            }
        }
    }
}
