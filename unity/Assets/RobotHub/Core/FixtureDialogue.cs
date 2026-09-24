using System;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using RobotHub.Simulation;
using UnityEngine;

namespace RobotHub
{
    public enum FixtureStage { Ready, Processing, Announcing, AwaitingResult, Acting, Completed, Refused, Cancelled }
    // Fixed local script for testing cancellation. No LLM, microphone or synthesized audio.
    public sealed class FixtureDialogue
    {
        [Serializable] sealed class Parameters { }
        [Serializable] sealed class Proposal
        {
            public int version=1;
            public string requestId, generation, robot, application, instance, backend="simulated", action;
            public Parameters parameters=new Parameters();
        }
        readonly SimulatedAdapter adapter;
        readonly CommandGateway gateway;
        readonly ProposalInbox inbox;
        readonly ITrainerProvider provider;
        Task<TrainerReply> response;
        CancellationTokenSource requestCancellation;
        string announcement;
        readonly double providerTimeout;
        Guid request;
        double elapsed;
        string pending;
        public FixtureStage Stage { get; private set; } = FixtureStage.Ready;
        public string Message { get; private set; } = "Local phrase fixture: try hello, demo, just talk, easier or stop. No AI or audio.";
        public bool Busy => Stage==FixtureStage.Processing || Stage==FixtureStage.Announcing || Stage==FixtureStage.AwaitingResult || Stage==FixtureStage.Acting;
        public FixtureDialogue(SimulatedAdapter adapter,CommandGateway gateway,ProposalInbox inbox,ITrainerProvider provider=null)
        {
            this.adapter=adapter; this.gateway=gateway; this.inbox=inbox;
            this.provider=provider ?? new LocalTrainerProvider();
            providerTimeout=this.provider is OpenAiTrainerProvider ? 25 : 5;
            if(this.provider is OpenAiTrainerProvider) Message="Live OpenAI text mode. Your submitted text is sent to OpenAI. Simulation only; type stop to cancel.";
            LocalTrainerProvider.Prompt(adapter.Context); // Fail explicitly if the packaged app profile is missing.
            gateway.Token.Register(()=> { CancelRequest(); pending=null; response=null; Stage=FixtureStage.Cancelled; Message="Cancelled. Start a new simulation to continue."; });
        }
        void CancelRequest()
        {
            if(requestCancellation==null) return;
            try { requestCancellation.Cancel(); } catch(AggregateException) { }
            requestCancellation.Dispose(); requestCancellation=null;
        }
        public bool Submit(string text)
        {
            // Stop recognition is an exact text fixture, not speech recognition or an LLM decision.
            if(string.Equals(text?.Trim(),"stop",StringComparison.OrdinalIgnoreCase)) { inbox.PriorityStop(); return true; }
            if(gateway.Token.IsCancellationRequested || Busy || adapter.State!=ActivityState.Idle) return false;
            if(string.IsNullOrWhiteSpace(text) || text.Length>512) return false;
            request=Guid.NewGuid(); elapsed=0;
            CancelRequest(); requestCancellation=new CancellationTokenSource();
            try
            {
                response=provider.Respond(adapter.Context,text,requestCancellation.Token);
                response?.ContinueWith(t=> { var observed=t.Exception; },TaskContinuationOptions.OnlyOnFaulted);
            }
            catch { CancelRequest(); Stage=FixtureStage.Refused; Message="Provider failed; no movement requested."; return false; }
            Stage=FixtureStage.Processing; Message="Preparing the trainer response…"; return true;
        }
        public void Tick(double seconds)
        {
            if(double.IsNaN(seconds) || double.IsInfinity(seconds) || seconds<0) throw new ArgumentOutOfRangeException(nameof(seconds));
            gateway.Poll();
            if(gateway.Token.IsCancellationRequested) return;
            elapsed+=seconds;
            if(Stage==FixtureStage.Processing && elapsed>=.4)
            {
                if(response==null || response.IsCanceled || response.IsFaulted || elapsed>=providerTimeout)
                { CancelRequest(); response=null; Stage=FixtureStage.Refused; Message="Provider failed or timed out; no movement requested."; return; }
                if(!response.IsCompleted) return;
                var reply=response.Result; response=null;
                requestCancellation.Dispose(); requestCancellation=null;
                if(reply==null || !Enum.IsDefined(typeof(TrainerReplyKind),reply.Kind) || string.IsNullOrWhiteSpace(reply.Text) || reply.Text.Length>600 ||
                    (reply.Kind==TrainerReplyKind.Action ? !gateway.Capabilities.Contains(reply.Action) || reply.Action=="set_pace" : reply.Action!=null))
                { Stage=FixtureStage.Refused; Message="Invalid provider response; no movement requested."; return; }
                if(reply.Kind!=TrainerReplyKind.Action)
                { Stage=reply.Kind==TrainerReplyKind.Talk ? FixtureStage.Completed : FixtureStage.Refused; Message=reply.Text; return; }
                var c=adapter.Context;
                pending=JsonUtility.ToJson(new Proposal { requestId=request.ToString("D"),generation=c.Generation.ToString("D"),
                    robot=c.RobotId,application=c.ApplicationId,instance=c.InstanceId,action=reply.Action });
                announcement=reply.Text;
                Stage=FixtureStage.Announcing; elapsed=0;
                Message=announcement;
            }
            else if(Stage==FixtureStage.Announcing && elapsed>=.5)
            {
                bool queued=inbox.Enqueue(pending); pending=null;
                Stage=queued ? FixtureStage.AwaitingResult : FixtureStage.Refused;
                Message=queued ? "Waiting for validated command feedback…" : "Command queue refused the response.";
            }
            if(Stage==FixtureStage.AwaitingResult || Stage==FixtureStage.Acting)
            {
                var result=gateway.FindResult(request);
                if(result==null) return;
                if(result.Phase==ActionPhase.Completed) { Stage=FixtureStage.Completed; Message="The simulated preview completed."; }
                else if(result.Phase==ActionPhase.Accepted || result.Phase==ActionPhase.Running)
                { Stage=FixtureStage.Acting; Message="The simulated preview is active; completion is not yet confirmed."; }
                else { Stage=FixtureStage.Refused; Message="The preview did not complete: "+result.Code; }
            }
        }
    }
}
