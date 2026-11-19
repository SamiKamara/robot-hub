using System;
using System.Threading;
using NAudio.Dsp;

namespace RobotHub
{
    public readonly struct AutomaticVoiceDecision
    {
        public readonly bool SpeechStarted, Discarded;
        public readonly byte[] Wav;
        public readonly string Reason;
        internal AutomaticVoiceDecision(bool started,byte[] wav,bool discarded,string reason)
        { SpeechStarted=started; Wav=wav; Discarded=discarded; Reason=reason; }
    }

    // Owner-thread policy only. The caller supplies the current turn gate and owns
    // microphone permission, movement pause, transcription and all device lifetime.
    public sealed class AutomaticVoicePolicy
    {
        public const double AnalysisSeconds=.02, StartRms=.010, ContinueRms=.003;
        public const double SilenceSeconds=.8, MinimumVoicedSeconds=.25, PreRollSeconds=.2;
        public const int MaximumSeconds=SpeechPcm.MaxSeconds;
        const int BackgroundWindows=30;
        const double NoisyRoomContinueRms=.008;
        static long nextEpoch;
        readonly int rate, silenceSamples, minimumVoicedSamples;
        readonly float[] window, preRoll, turn;
        readonly double[] background;
        BiQuadFilter humFilter;
        int backgroundCount;
        double backgroundRms;
        int windowCount, preRollStart, preRollCount, turnCount, voicedSamples, quietSamples;
        double windowEnergy;
        public long Epoch { get; private set; }
        public bool Enabled { get; private set; }
        public bool Speaking { get; private set; }
        public bool AwaitingReset { get; private set; }
        internal bool MeasuringBackground => background!=null && backgroundCount<background.Length;
        public AutomaticVoicePolicy(int sampleRate=SpeechPcm.Rate) : this(sampleRate,false) { }
        internal AutomaticVoicePolicy(int sampleRate,bool reduceSteadyNoise)
        {
            if(sampleRate<8000 || sampleRate>96000) throw new ArgumentOutOfRangeException(nameof(sampleRate));
            rate=sampleRate;
            if(reduceSteadyNoise) background=new double[BackgroundWindows];
            window=new float[(int)Math.Ceiling(rate*AnalysisSeconds)];
            preRoll=new float[(int)Math.Floor(rate*PreRollSeconds)];
            turn=new float[rate*MaximumSeconds];
            silenceSamples=(int)Math.Ceiling(rate*SilenceSeconds);
            minimumVoicedSamples=(int)Math.Ceiling(rate*MinimumVoicedSeconds);
            Epoch=Interlocked.Increment(ref nextEpoch);
        }
        public long SetEnabled(bool enabled)
        { Enabled=enabled; RelearnBackground(); return Reset(); }
        internal void RelearnBackground() { backgroundCount=0; backgroundRms=0; }
        public long Reset()
        {
            ClearBuffers(); AwaitingReset=false;
            if(background!=null) humFilter=BiQuadFilter.HighPassFilter(rate,160,.7071f);
            Epoch=Interlocked.Increment(ref nextEpoch); return Epoch;
        }
        void ClearBuffers()
        {
            Array.Clear(window,0,window.Length); Array.Clear(preRoll,0,preRoll.Length); Array.Clear(turn,0,turn.Length);
            windowCount=preRollStart=preRollCount=turnCount=voicedSamples=quietSamples=0;
            windowEnergy=0; Speaking=false;
        }
        AutomaticVoiceDecision Discard(string reason)
        { ClearBuffers(); return new AutomaticVoiceDecision(false,null,true,reason); }
        void RememberQuietWindow()
        {
            for(int i=0;i<windowCount;i++)
            {
                if(preRollCount<preRoll.Length)
                { preRoll[(preRollStart+preRollCount)%preRoll.Length]=window[i]; preRollCount++; }
                else { preRoll[preRollStart]=window[i]; preRollStart=(preRollStart+1)%preRoll.Length; }
            }
        }
        void BeginTurn()
        {
            for(int i=0;i<preRollCount;i++) turn[turnCount++]=preRoll[(preRollStart+i)%preRoll.Length];
            Array.Clear(preRoll,0,preRoll.Length); preRollStart=preRollCount=0;
            Speaking=true;
        }
        AutomaticVoiceDecision Finish(bool started,string reason)
        {
            if(voicedSamples<minimumVoicedSamples || turnCount<rate/4)
            {
                ClearBuffers();
                return new AutomaticVoiceDecision(started,null,true,"short-noise");
            }
            var samples=new float[turnCount]; Array.Copy(turn,samples,turnCount);
            byte[] wav=SpeechPcm.Wav(samples,rate);
            Array.Clear(samples,0,samples.Length); ClearBuffers(); AwaitingReset=true;
            return new AutomaticVoiceDecision(started,wav,false,reason);
        }
        public AutomaticVoiceDecision Push(float[] mono,int sampleRate,long epoch,bool canListen)
        {
            // Stale capture must not clear a newer active turn.
            if(epoch!=Epoch) return new AutomaticVoiceDecision(false,null,true,"stale-capture");
            if(!Enabled) return new AutomaticVoiceDecision(false,null,false,"disabled");
            if(!canListen)
            {
                bool discarded=Speaking; ClearBuffers();
                return new AutomaticVoiceDecision(false,null,discarded,"turn-gate-closed");
            }
            if(AwaitingReset) return new AutomaticVoiceDecision(false,null,false,"awaiting-reset");
            if(sampleRate!=rate) return Discard("audio-rate-changed");
            if(mono==null) return Discard("invalid-audio");
            bool started=false;
            for(int sample=0;sample<mono.Length;sample++)
            {
                float value=mono[sample];
                if(float.IsNaN(value) || float.IsInfinity(value)) return Discard("invalid-audio");
                value=Math.Max(-1,Math.Min(1,value));
                window[windowCount++]=value;
                // Weight the activity detector only. Transcription receives the original PCM.
                double detection=humFilter?.Transform(value) ?? value;
                windowEnergy+=detection*detection;
                if(windowCount<window.Length) continue;
                double rms=Math.Sqrt(windowEnergy/windowCount);
                if(MeasuringBackground)
                {
                    background[backgroundCount++]=rms;
                    if(!MeasuringBackground)
                    {
                        Array.Sort(background);
                        backgroundRms=background[background.Length/2];
                    }
                    windowCount=0; windowEnergy=0;
                    continue;
                }
                double onset=background==null ? StartRms : Math.Max(StartRms,2*backgroundRms);
                double continuation=background==null ? ContinueRms : Math.Max(NoisyRoomContinueRms,1.55*backgroundRms);
                if(!Speaking && rms>=onset) { BeginTurn(); started=true; }
                if(Speaking)
                {
                    int count=Math.Min(windowCount,turn.Length-turnCount);
                    Array.Copy(window,0,turn,turnCount,count); turnCount+=count;
                    if(rms>=continuation) { voicedSamples+=count; quietSamples=0; }
                    else quietSamples+=count;
                    // Stop after the first end-of-turn; never upload the remainder
                    // of a large capture buffer as a second automatic request.
                    if(turnCount==turn.Length) return Finish(started,"maximum-duration");
                    if(quietSamples>=silenceSamples) return Finish(started,"silence");
                }
                else
                {
                    RememberQuietWindow();
                    if(background!=null) backgroundRms+=.01*(rms-backgroundRms);
                }
                Array.Clear(window,0,window.Length); windowCount=0; windowEnergy=0;
            }
            return new AutomaticVoiceDecision(started,null,false,"");
        }
    }
}
