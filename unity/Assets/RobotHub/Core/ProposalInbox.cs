using System;
using System.Collections.Generic;

namespace RobotHub
{
    // Producers enqueue only. The Unity owner thread parses/dispatches one result per frame.
    public sealed class ProposalInbox
    {
        readonly object sync=new object();
        readonly Queue<string> queue=new Queue<string>();
        readonly CommandGateway gateway;
        bool closed;
        public string LastCode { get; private set; }
        public ProposalInbox(CommandGateway gateway)
        {
            this.gateway=gateway;
            gateway.Token.Register(()=> { lock(sync) { closed=true; queue.Clear(); } });
        }
        public bool Enqueue(string json)
        {
            lock(sync)
            {
                if(closed || json==null || json.Length>4096 || queue.Count>=8) return false;
                queue.Enqueue(json); return true;
            }
        }
        public CommandResult DrainOne()
        {
            string json;
            lock(sync) { if(closed || queue.Count==0) return null; json=queue.Dequeue(); }
            if(!ProposalJson.TryParse(json,out var proposal)) { LastCode="invalid-json"; return null; }
            var result=gateway.Submit(proposal); LastCode=result.Code; return result;
        }
        public void DiscardPending() { lock(sync) queue.Clear(); }
        // Called on owner thread by the future recognized-stop path; never waits behind queue.
        public void PriorityStop() { gateway.Stop(); LastCode="stopped"; }
    }
}
