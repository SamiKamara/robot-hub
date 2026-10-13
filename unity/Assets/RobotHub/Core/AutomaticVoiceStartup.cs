using System;
using RobotHub.Simulation;

namespace RobotHub
{
    // Shell and controlled checks share the same readiness decision. Device
    // factories run only after eligibility; catalog/settings never open capture.
    public static class AutomaticVoiceStartup
    {
        internal static bool Start(SimulationSession session,ProviderSettings settings,bool live,bool eligible,
            Func<IAudioProvider> audio=null,ISpeechOutput output=null,IAudioInput input=null)
        {
            if(!eligible || !live || !settings.HasKey || !settings.VoiceEnabled || session==null ||
                session.Context.Backend!=Backend.Simulated || session.Voice!=null ||
                !session.Adapter.Accepting || session.Dialogue.Busy) return false;
            session.EnableVoice(audio!=null ? audio() : new OpenAiAudioProvider(settings.Credential),true,output,input);
            return session.Voice?.AutomaticEnabled==true;
        }
    }
}
