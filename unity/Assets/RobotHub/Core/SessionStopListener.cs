using System;
using System.Diagnostics;
using System.Threading;
using UnityEngine.Windows.Speech;

namespace RobotHub
{
    public interface IStopRecognizer : IDisposable
    {
        event Action Recognized;
        bool Running { get; }
        void Start();
    }
    // Windows selects the recognition input; this is separate from Unity's recording device.
    public sealed class WindowsStopRecognizer : IStopRecognizer
    {
        KeywordRecognizer recognizer;
        public event Action Recognized;
        public bool Running => recognizer!=null && recognizer.IsRunning;
        public void Start()
        {
            if(!PhraseRecognitionSystem.isSupported) throw new InvalidOperationException("Windows speech unavailable.");
            recognizer=new KeywordRecognizer(new[]{"stop"},ConfidenceLevel.Medium);
            recognizer.OnPhraseRecognized+=OnPhrase;
            recognizer.Start();
            if(!Running) throw new InvalidOperationException("Windows speech did not start.");
        }
        void OnPhrase(PhraseRecognizedEventArgs args)
        { if(string.Equals(args.text,"stop",StringComparison.OrdinalIgnoreCase)) Recognized?.Invoke(); }
        public void Dispose()
        {
            if(recognizer==null) return;
            recognizer.OnPhraseRecognized-=OnPhrase;
            try { if(recognizer.IsRunning) recognizer.Stop(); }
            finally { recognizer.Dispose(); recognizer=null; }
        }
    }
    // Callbacks never touch Unity/session objects. Main-thread Tick owns cancellation.
    public sealed class SessionStopListener : IDisposable
    {
        readonly IStopRecognizer recognizer;
        readonly CommandGateway gateway;
        readonly CancellationTokenRegistration cancellation;
        long recognizedAt;
        int closed;
        public double LastDispatchMilliseconds { get; private set; }
        public bool Running => closed==0 && recognizer.Running;
        public SessionStopListener(CommandGateway gateway,IStopRecognizer recognizer)
        {
            this.gateway=gateway; this.recognizer=recognizer;
            recognizer.Recognized+=OnRecognized;
            cancellation=gateway.Token.Register(Dispose);
            try { if(gateway.Token.IsCancellationRequested) throw new OperationCanceledException(); recognizer.Start(); }
            catch { Dispose(); throw; }
        }
        void OnRecognized()
        { if(Volatile.Read(ref closed)==0) Interlocked.CompareExchange(ref recognizedAt,Stopwatch.GetTimestamp(),0); }
        public void Tick()
        {
            if(closed!=0) return;
            long at=Interlocked.Exchange(ref recognizedAt,0);
            if(at!=0)
            {
                LastDispatchMilliseconds=(Stopwatch.GetTimestamp()-at)*1000.0/Stopwatch.Frequency;
                gateway.Stop();
            }
            else if(!recognizer.Running) gateway.Stop(); // Loss of an enabled listener stops this session.
        }
        public void Dispose()
        {
            if(Interlocked.Exchange(ref closed,1)!=0) return;
            recognizer.Recognized-=OnRecognized;
            Interlocked.Exchange(ref recognizedAt,0);
            recognizer.Dispose(); cancellation.Dispose();
        }
    }
}
