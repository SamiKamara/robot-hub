using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using RobotHub.Simulation;

namespace RobotHub
{
    public sealed class CommandResult
    {
        public readonly int Version = 1;
        public readonly Guid Request, Generation;
        public readonly ActionPhase Phase;
        public readonly string Code;
        public CommandResult(Guid request, Guid generation, ActionPhase phase, string code)
        { Request=request; Generation=generation; Phase=phase; Code=code; }
    }
    public sealed class CommandGateway
    {
        readonly SimulatedAdapter adapter;
        readonly IReadOnlyCollection<string> allowed;
        readonly Dictionary<Guid, CommandResult> results = new Dictionary<Guid, CommandResult>();
        readonly Dictionary<Guid,string> payloads = new Dictionary<Guid,string>();
        readonly Queue<string> events = new Queue<string>();
        readonly CancellationTokenSource cancellation = new CancellationTokenSource();
        Guid active;
        bool stopped;
        public CancellationToken Token => cancellation.Token;
        public IReadOnlyCollection<string> Capabilities => Array.AsReadOnly(adapter.Commands.Select(c=>c.Id)
            .Concat(new[]{"pause","resume","stop"}).Concat(adapter is IPaceControl ? new[]{"set_pace"} : Array.Empty<string>()).Where(allowed.Contains).ToArray());
        public string[] Events => events.ToArray();
        public CommandResult FindResult(Guid id) { Poll(); return results.TryGetValue(id,out var result) ? result : null; }
        public CommandGateway(SimulatedAdapter adapter)
        { this.adapter=adapter ?? throw new ArgumentNullException(nameof(adapter)); allowed=PreviewActionProfiles.For(adapter.Context); }
        public Dictionary<string,object> Proposal(string action, Guid? request=null, string pace=null) => new Dictionary<string,object> {
            ["version"]=1, ["requestId"]=(request ?? Guid.NewGuid()).ToString("D"),
            ["generation"]=adapter.Context.Generation.ToString("D"), ["robot"]=adapter.Context.RobotId,
            ["application"]=adapter.Context.ApplicationId, ["instance"]=adapter.Context.InstanceId,
            ["backend"]="simulated", ["action"]=action,
            ["parameters"]=pace==null ? new Dictionary<string,object>() : new Dictionary<string,object>{{"level",pace}}
        };
        CommandResult Result(Guid id, ActionPhase phase, string code, bool remember=false)
        {
            var value=new CommandResult(id,adapter.Context.Generation,phase,code);
            if(remember) results[id]=value;
            // Only fixed codes, opaque IDs and local model time; never input text or credentials.
            if(events.Count==128) events.Dequeue();
            events.Enqueue(adapter.Clock.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)+" "+id.ToString("N")+" "+code);
            return value;
        }
        public void Poll()
        {
            if(active!=Guid.Empty)
            {
                results[active]=new CommandResult(active,adapter.Context.Generation,adapter.Phase,"adapter-feedback");
                if(adapter.Phase==ActionPhase.Completed || adapter.Phase==ActionPhase.Failed || adapter.Phase==ActionPhase.Interrupted) active=Guid.Empty;
            }
            if(!adapter.Accepting && !stopped) Stop();
        }
        public void Stop()
        {
            if(stopped) return;
            stopped=true; // Invalidate first; callback failures cannot suppress stop.
            try { cancellation.Cancel(); }
            catch(AggregateException) { Result(Guid.Empty,ActionPhase.Failed,"cancellation-callback-failed"); }
            finally
            {
                adapter.Stop();
                if(active!=Guid.Empty) Result(active,ActionPhase.Interrupted,"stopped",true);
                active=Guid.Empty;
            }
        }
        public CommandResult Submit(IDictionary<string,object> proposal)
        {
            Poll();
            var required=new[]{"version","requestId","generation","robot","application","instance","backend","action","parameters"};
            if(proposal==null || proposal.Count!=required.Length || required.Any(k=>!proposal.ContainsKey(k)))
                return Result(Guid.Empty,ActionPhase.Rejected,"invalid-fields");
            if(!(proposal["requestId"] is string request) || !Guid.TryParseExact(request,"D",out var id) || id==Guid.Empty)
                return Result(Guid.Empty,ActionPhase.Rejected,"invalid-request");
            var context=adapter.Context;
            if(!(proposal["version"] is int version) || version!=1 ||
                !Equals(proposal["generation"],context.Generation.ToString("D")) ||
                !Equals(proposal["robot"],context.RobotId) || !Equals(proposal["application"],context.ApplicationId) ||
                !Equals(proposal["instance"],context.InstanceId) || !Equals(proposal["backend"],"simulated"))
                return Result(id,ActionPhase.Rejected,"invalid-context");
            if(!(proposal["action"] is string action) || !Capabilities.Contains(action) ||
                !(proposal["parameters"] is IDictionary<string,object> parameters))
                return Result(id,ActionPhase.Rejected,"unsupported-action");
            if(action=="set_pace" ? parameters.Count!=1 || !parameters.TryGetValue("level",out var level) ||
                !(level is string text) || (text!="slow" && text!="normal") : parameters.Count!=0)
                return Result(id,ActionPhase.Rejected,"invalid-parameters");
            if(action=="stop") { Stop(); return Result(id,ActionPhase.Interrupted,"stopped"); }
            string fingerprint=action+(action=="set_pace" ? ":"+(string)parameters["level"] : "");
            if(results.TryGetValue(id,out var prior)) return payloads[id]==fingerprint ? prior : Result(id,ActionPhase.Rejected,"request-id-conflict");
            if(stopped || !adapter.Accepting) return Result(id,ActionPhase.Rejected,"session-ended");
            if(results.Count>=256) return Result(id,ActionPhase.Rejected,"session-request-limit");
            payloads[id]=fingerprint;
            bool accepted;
            if(action=="pause") accepted=adapter.Pause();
            else if(action=="resume") accepted=adapter.Resume();
            else if(action=="set_pace") accepted=((IPaceControl)adapter).SetPace((string)parameters["level"]);
            else
            {
                // Reserve ID before dispatch; an ambiguous exception must never retry movement.
                Result(id,ActionPhase.Accepted,"dispatching",true);
                try { accepted=adapter.Execute(context,action); }
                catch { Stop(); return Result(id,ActionPhase.Failed,"ambiguous-dispatch",true); }
                if(accepted) active=id;
                return Result(id,accepted ? ActionPhase.Accepted : ActionPhase.Rejected,accepted ? "accepted" : "adapter-rejected",true);
            }
            return Result(id,accepted ? ActionPhase.Completed : ActionPhase.Rejected,accepted ? "control-applied" : "adapter-rejected",true);
        }
    }
}
