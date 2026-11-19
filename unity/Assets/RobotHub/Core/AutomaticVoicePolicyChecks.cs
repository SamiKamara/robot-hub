using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace RobotHub
{
    // Fixed synthetic samples only: no devices, cloud requests or voicedata logs.
    public static class AutomaticVoicePolicyChecks
    {
        sealed class Stream
        {
            public readonly AutomaticVoicePolicy Policy;
            public readonly List<byte[]> Turns=new List<byte[]>();
            public int Starts, Discards;
            public string LastReason;
            public Stream(int rate=SpeechPcm.Rate,bool reduceSteadyNoise=false)
            { Policy=new AutomaticVoicePolicy(rate,reduceSteadyNoise); Policy.SetEnabled(true); }
            public void Feed(float[] samples,int rate=SpeechPcm.Rate,int chunk=731)
            {
                for(int offset=0;offset<samples.Length;offset+=chunk)
                {
                    int length=Math.Min(chunk,samples.Length-offset); var block=new float[length];
                    Array.Copy(samples,offset,block,0,length);
                    Remember(Policy.Push(block,rate,Policy.Epoch,true));
                }
            }
            public void Remember(AutomaticVoiceDecision decision)
            {
                if(decision.SpeechStarted) Starts++;
                if(decision.Discarded) Discards++;
                if(decision.Wav!=null) Turns.Add(decision.Wav);
                if((decision.SpeechStarted || decision.Discarded || decision.Wav!=null) && !string.IsNullOrEmpty(decision.Reason))
                    LastReason=decision.Reason;
            }
        }
        static void Require(bool value,string message)
        { if(!value) throw new Exception("Automatic voice: "+message); }
        static float[] Quiet(double seconds,int rate=SpeechPcm.Rate,float level=0)
        { var samples=new float[(int)Math.Round(seconds*rate)]; if(level!=0) for(int i=0;i<samples.Length;i++) samples[i]=level; return samples; }
        static float[] Speech(double seconds,int rate=SpeechPcm.Rate)
        {
            var samples=new float[(int)Math.Round(seconds*rate)];
            for(int i=0;i<samples.Length;i++) samples[i]=(float)(.03*Math.Sin(2*Math.PI*240*i/rate));
            return samples;
        }
        static float[] Join(params float[][] parts)
        {
            var result=new float[parts.Sum(p=>p.Length)]; int offset=0;
            foreach(var part in parts) { Array.Copy(part,0,result,offset,part.Length); offset+=part.Length; }
            return result;
        }
        static int SampleCount(byte[] wav,int rate)
        {
            Require(wav!=null && wav.Length>=44 && BitConverter.ToInt32(wav,24)==rate &&
                BitConverter.ToInt16(wav,22)==1 && BitConverter.ToInt16(wav,34)==16 &&
                BitConverter.ToInt32(wav,40)==wav.Length-44,"invalid returned mono PCM WAV");
            return (wav.Length-44)/2;
        }
        public static void Run()
        {
            SilenceAndNaturalTurn();
            ReachyRoomNoiseEndsTurn();
            ShortNoiseAndDurationCap();
            GatesAndEpochIsolation();
            StreamAndInputBoundaries();
            Debug.Log("HUB_AUTOMATIC_VOICE_POLICY_PASS: silence/noise refusal, completed bounded turns, half-duplex gate, reset/disable epoch isolation and capture-chunk independence; synthetic samples only.");
        }
        static void SilenceAndNaturalTurn()
        {
            var stream=new Stream();
            stream.Feed(Quiet(30)); stream.Feed(Quiet(3,level:.002f));
            Require(stream.Starts==0 && stream.Turns.Count==0 && !stream.Policy.Speaking && !stream.Policy.AwaitingReset,
                "continuous room silence/below-baseline sound produced an upload");
            stream.Feed(Speech(.32));
            Require(stream.Starts==1 && stream.Policy.Speaking && stream.Turns.Count==0,"speech did not start a held incomplete turn");
            stream.Feed(Quiet(.76));
            Require(stream.Turns.Count==0 && stream.Policy.Speaking,"short conversational gap ended the turn too early");
            stream.Feed(Quiet(.08));
            Require(stream.Turns.Count==1 && !stream.Policy.Speaking && stream.Policy.AwaitingReset && stream.LastReason=="silence",
                "completed speech/silence gap did not return exactly one turn");
            double seconds=SampleCount(stream.Turns[0],SpeechPcm.Rate)/(double)SpeechPcm.Rate;
            Require(seconds>=1.30 && seconds<=1.36,"quiet history escaped the bounded preroll or speech/tail was lost");
            stream.Feed(Join(Speech(.5),Quiet(1)));
            Require(stream.Starts==1 && stream.Turns.Count==1,"completed turn automatically restarted before explicit turn-gate reset");
        }
        static void ShortNoiseAndDurationCap()
        {
            var stream=new Stream(); stream.Feed(Quiet(.02,level:.2f)); stream.Feed(Quiet(1.5));
            Require(stream.Starts==1 && stream.Turns.Count==0 && stream.Discards==1 && !stream.Policy.AwaitingReset,
                "brief loud noise became a speech upload");
            stream.Feed(Join(Speech(.3),Quiet(1)));
            Require(stream.Starts==2 && stream.Turns.Count==1,"discarded short noise prevented the next valid turn");
            stream=new Stream(); stream.Feed(Speech(17),chunk:7919);
            Require(stream.Starts==1 && stream.Turns.Count==1 && stream.Policy.AwaitingReset &&
                SampleCount(stream.Turns[0],SpeechPcm.Rate)==SpeechPcm.Rate*15,
                "long speech was unbounded, cut below the cap or split into automatic uploads");
            stream.Policy.Reset(); stream.Feed(Quiet(2));
            Require(stream.Turns.Count==1 && !stream.Policy.Speaking,"reset replayed the remainder of capped speech");
        }
        static void ReachyRoomNoiseEndsTurn()
        {
            var stream=new Stream(reduceSteadyNoise:true);
            Require(stream.Policy.MeasuringBackground,"Reachy voice did not start measuring room noise");
            stream.Feed(ReachyRoomNoise(17));
            Require(!stream.Policy.MeasuringBackground && stream.Starts==0 && stream.Turns.Count==0,
                "steady loud room noise started or uploaded a turn");
            var speech=Speech(.5);
            var overlap=ReachyRoomNoise(.5);
            for(int i=0;i<speech.Length;i++) speech[i]=2.5f*speech[i]+overlap[i];
            stream.Feed(speech);
            Require(stream.Starts==1 && stream.Policy.Speaking,"speech over the hum did not start a turn");
            stream.Feed(ReachyRoomNoise(1));
            Require(stream.Turns.Count==1 && stream.LastReason=="silence","room noise prolonged the turn after speech stopped");
            stream.Policy.Reset();
            Require(!stream.Policy.MeasuringBackground,"every turn reset the learned room noise");
            stream.Feed(Join(speech,ReachyRoomNoise(1)));
            Require(stream.Turns.Count==2 && stream.LastReason=="silence","reopened capture missed the next speech turn");
            stream.Policy.RelearnBackground(); stream.Policy.Reset();
            Require(stream.Policy.MeasuringBackground,"explicit room-noise recheck retained the old baseline");
        }
        static float[] ReachyRoomNoise(double seconds)
        {
            var samples=new float[(int)Math.Round(seconds*SpeechPcm.Rate)];
            for(int i=0;i<samples.Length;i++)
            {
                double t=2*Math.PI*i/SpeechPcm.Rate;
                samples[i]=(float)(.08*Math.Sin(60*t)+.027*Math.Sin(375*t)+.008*Math.Sin(625*t));
            }
            return samples;
        }
        static void GatesAndEpochIsolation()
        {
            var stream=new Stream(); long old=stream.Policy.Epoch; stream.Feed(Speech(.16));
            Require(stream.Policy.Speaking,"gate-discard speech setup");
            var blocked=stream.Policy.Push(Speech(.5),SpeechPcm.Rate,old,false);
            Require(blocked.Discarded && blocked.Wav==null && !stream.Policy.Speaking,"closed half-duplex gate retained or uploaded partial speech");
            stream.Policy.Reset();
            var late=stream.Policy.Push(Join(Speech(.4),Quiet(1)),SpeechPcm.Rate,old,true);
            Require(!late.SpeechStarted && late.Wav==null && !stream.Policy.Speaking,"old capture epoch restarted a discarded turn");
            stream.Feed(Quiet(1)); Require(stream.Turns.Count==0,"quiet after closed gate uploaded abandoned audio");
            old=stream.Policy.Epoch; stream.Feed(Speech(.16)); stream.Policy.Reset(); stream.Feed(Quiet(1));
            Require(stream.Turns.Count==0 && !stream.Policy.Speaking,"reset submitted a partial turn");
            stream.Policy.SetEnabled(false);
            var disabled=stream.Policy.Push(Join(Speech(.4),Quiet(1)),SpeechPcm.Rate,stream.Policy.Epoch,true);
            Require(!disabled.SpeechStarted && disabled.Wav==null && !stream.Policy.Enabled,"disabled policy captured speech");
            stream.Policy.SetEnabled(true); stream.Feed(Speech(.16));
            Require(stream.Policy.Speaking,"re-enabled partial turn setup");
            late=stream.Policy.Push(Join(Speech(.4),Quiet(1)),SpeechPcm.Rate,old,true);
            Require(!late.SpeechStarted && late.Wav==null && stream.Policy.Speaking,"late old epoch corrupted the newer partial turn");
            stream.Feed(Join(Speech(.16),Quiet(1)));
            Require(stream.Turns.Count==1 && stream.Policy.AwaitingReset,"valid newer turn was lost after stale/disabled input");
            var other=new AutomaticVoicePolicy(); other.SetEnabled(true);
            Require(other.Epoch!=stream.Policy.Epoch && other.Push(Speech(.5),SpeechPcm.Rate,stream.Policy.Epoch,true).Wav==null &&
                !other.Speaking,"capture token from another session activated the new policy");
        }
        static void StreamAndInputBoundaries()
        {
            var samples=Join(Quiet(.6),Speech(.4),Quiet(1));
            var narrow=new Stream(); var wide=new Stream(); narrow.Feed(samples,chunk:73); wide.Feed(samples,chunk:7919);
            Require(narrow.Starts==1 && wide.Starts==1 && narrow.Turns.Count==1 && wide.Turns.Count==1 &&
                narrow.Turns[0].SequenceEqual(wide.Turns[0]),"capture buffer boundaries changed detected speech or returned audio");
            var highRate=new Stream(48000); highRate.Feed(Join(Quiet(.4,48000),Speech(.4,48000),Quiet(1,48000)),48000,1193);
            Require(highRate.Turns.Count==1 && SampleCount(highRate.Turns[0],48000)>48000,"actual supported input rate was mislabeled or lost");
            var stream=new Stream(); stream.Feed(Speech(.16));
            var changed=stream.Policy.Push(Speech(.4,48000),48000,stream.Policy.Epoch,true);
            Require(changed.Discarded && changed.Wav==null && !stream.Policy.Speaking,"changed input format joined an existing turn");
            stream.Feed(Speech(.16));
            var invalid=stream.Policy.Push(new[]{float.NaN},SpeechPcm.Rate,stream.Policy.Epoch,true);
            Require(invalid.Discarded && invalid.Wav==null && !stream.Policy.Speaking,"non-finite capture entered returned audio");
            stream.Feed(Quiet(1)); Require(stream.Turns.Count==0,"invalid capture left partial speech uploadable");
            foreach(int rate in new[]{7999,96001})
            {
                bool rejected=false; try { new AutomaticVoicePolicy(rate); } catch(ArgumentOutOfRangeException) { rejected=true; }
                Require(rejected,"unsupported PCM rate accepted");
            }
        }
    }
}
