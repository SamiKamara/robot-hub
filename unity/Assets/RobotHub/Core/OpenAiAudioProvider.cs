using System;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;

namespace RobotHub
{
    public interface ITrainerSpeech
    {
        Task Speak(string text, CancellationToken cancellation);
    }
    public interface IAudioProvider : IDisposable
    {
        Task<string> Transcribe(byte[] wav, CancellationToken cancellation);
        Task<byte[]> Synthesize(string text, CancellationToken cancellation);
    }
    public static class SpeechPcm
    {
        public const int Rate=24000, MaxSeconds=15, MaxOutputBytes=Rate*2*45;
        public static byte[] Wav(float[] samples,int rate)
        {
            if(samples==null || samples.Length<rate/4 || samples.Length>rate*MaxSeconds || rate<8000 || rate>96000)
                throw new ArgumentException("Recording length or rate invalid.");
            using(var stream=new MemoryStream())
            using(var writer=new BinaryWriter(stream))
            {
                writer.Write(Encoding.ASCII.GetBytes("RIFF")); writer.Write(36+samples.Length*2);
                writer.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); writer.Write(16); writer.Write((short)1); writer.Write((short)1);
                writer.Write(rate); writer.Write(rate*2); writer.Write((short)2); writer.Write((short)16);
                writer.Write(Encoding.ASCII.GetBytes("data")); writer.Write(samples.Length*2);
                foreach(var value in samples)
                {
                    if(float.IsNaN(value) || float.IsInfinity(value)) throw new ArgumentException("Invalid audio sample.");
                    writer.Write((short)(Math.Max(-1,Math.Min(1,value))*32767));
                }
                return stream.ToArray();
            }
        }
        public static float[] Decode(byte[] pcm)
        {
            if(pcm==null || pcm.Length<Rate/5 || pcm.Length>MaxOutputBytes || pcm.Length%2!=0)
                throw new FormatException("Invalid PCM audio.");
            var samples=new float[pcm.Length/2];
            for(int i=0;i<samples.Length;i++) samples[i]=(short)(pcm[i*2]|pcm[i*2+1]<<8)/32768f;
            return samples;
        }
    }
    // Fixed endpoints/models, in-memory audio only. No payload or transcript logging.
    public sealed class OpenAiAudioProvider : IAudioProvider
    {
        [Serializable] internal sealed class RequestTrace
        {
            public string route, phase="headers", failure="none";
            public int status, bytes;
            public double headersSeconds=-1, firstByteSeconds=-1, totalSeconds;
        }
        internal Action<RequestTrace> Trace;
        [Serializable] sealed class TranscriptEnvelope { public string text; }
        public const string TranscriptionModel="gpt-4o-mini-transcribe", SpeechModel="gpt-4o-mini-tts", Voice="coral";
        public const string TranscriptionVocabularyRevision="trainer-vocabulary-v2";
        internal const string TranscriptionVocabulary="Robot Hub exercise trainer conversation. Vocabulary: Reachy, Spot, elbow, shoulder mobility, side reach, alternating elbows, forward arm movement, micro-break, pushups, celebration, repeat, left, center, right, station, walking round, pause, resume, skip, stop. Transcribe only audible words; do not add commands.";
        readonly HttpClient client;
        readonly string key;
        readonly TimeSpan requestTimeout;
        public OpenAiAudioProvider(string key,HttpMessageHandler handler=null)
            : this(key,handler,TimeSpan.FromSeconds(30)) { }
        internal OpenAiAudioProvider(string key,HttpMessageHandler handler,TimeSpan requestTimeout)
        {
            if(string.IsNullOrWhiteSpace(key)) throw new ArgumentException("Saved key required.");
            this.key=key;
            if(requestTimeout<=TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(requestTimeout));
            this.requestTimeout=requestTimeout;
            client=new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect=false });
            // One deadline covers headers AND the streamed body (ResponseHeadersRead
            // otherwise stops HttpClient's timeout at the headers).
            client.Timeout=Timeout.InfiniteTimeSpan;
        }
        async Task<byte[]> Send(string route,HttpContent body,int limit,CancellationToken cancellation)
        {
            var trace=new RequestTrace { route=route };
            var clock=Stopwatch.StartNew();
            using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancellation))
            {
            deadline.CancelAfter(requestTimeout);
            try
            {
            using(var request=new HttpRequestMessage(HttpMethod.Post,"https://api.openai.com/v1/audio/"+route))
            {
                request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key); request.Content=body;
                cancellation.ThrowIfCancellationRequested();
                using(var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,deadline.Token).ConfigureAwait(false))
                {
                    trace.headersSeconds=clock.Elapsed.TotalSeconds; trace.status=(int)response.StatusCode; trace.phase="body";
                    if(!response.IsSuccessStatusCode) throw new InvalidOperationException("Provider HTTP failure "+(int)response.StatusCode);
                    using(var stream=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using(var buffer=new MemoryStream())
                    {
                        byte[] chunk=new byte[8192]; int count;
                        while((count=await stream.ReadAsync(chunk,0,chunk.Length,deadline.Token).ConfigureAwait(false))>0)
                        {
                            if(trace.firstByteSeconds<0) trace.firstByteSeconds=clock.Elapsed.TotalSeconds;
                            trace.bytes+=count;
                            if(buffer.Length+count>limit) throw new FormatException("Audio response exceeds limit."); buffer.Write(chunk,0,count);
                        }
                        deadline.Token.ThrowIfCancellationRequested(); trace.phase="complete"; return buffer.ToArray();
                    }
                }
            }
            }
            catch(OperationCanceledException) when(!cancellation.IsCancellationRequested && deadline.IsCancellationRequested)
            { trace.failure="audio-request-timeout"; throw new TimeoutException("Audio request timed out."); }
            catch(Exception e) { trace.failure=cancellation.IsCancellationRequested ? "caller-cancelled" : OpenAiTrainerProvider.FailureCode(e); throw; }
            finally { trace.totalSeconds=clock.Elapsed.TotalSeconds; Trace?.Invoke(trace); }
            }
        }
        public async Task<string> Transcribe(byte[] wav,CancellationToken cancellation)
        {
            if(wav==null || wav.Length<44 || wav.Length>96000*2*SpeechPcm.MaxSeconds+44) throw new ArgumentException("Invalid recording.");
            // Request owns the form; Unity Mono's MultipartContent cannot be disposed twice.
            var form=new MultipartFormDataContent();
            {
                form.Add(new StringContent(TranscriptionModel),"model");
                form.Add(new StringContent("en"),"language");
                form.Add(new StringContent(TranscriptionVocabulary),"prompt");
                form.Add(new StringContent("json"),"response_format");
                var audio=new ByteArrayContent(wav); audio.Headers.ContentType=new MediaTypeHeaderValue("audio/wav");
                form.Add(audio,"file","turn.wav");
                var bytes=await Send("transcriptions",form,8192,cancellation).ConfigureAwait(false);
                var envelope=UnityEngine.JsonUtility.FromJson<TranscriptEnvelope>(Encoding.UTF8.GetString(bytes));
                string text=envelope?.text;
                if(string.IsNullOrWhiteSpace(text) || text.Length>512) throw new FormatException("Invalid transcript.");
                return text.Trim();
            }
        }
        public async Task<byte[]> Synthesize(string text,CancellationToken cancellation)
        {
            if(string.IsNullOrWhiteSpace(text) || text.Length>600) throw new ArgumentException("Invalid speech text.");
            string json="{\"model\":\""+SpeechModel+"\",\"voice\":\""+Voice+"\",\"response_format\":\"pcm\",\"input\":"+OpenAiTrainerProvider.Quote(text)+"}";
            var bytes=await Send("speech",new StringContent(json,Encoding.UTF8,"application/json"),SpeechPcm.MaxOutputBytes,cancellation).ConfigureAwait(false);
            SpeechPcm.Decode(bytes); return bytes;
        }
        public void Dispose() { client.Dispose(); }
    }
}
