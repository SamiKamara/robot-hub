using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace RobotHub
{
    public sealed class OpenAiTrainerProvider : ITrainerProvider, IDisposable
    {
        [Serializable] sealed class Envelope { public string status; public Output[] output; }
        [Serializable] sealed class Output { public string type; public Content[] content; }
        [Serializable] sealed class Content { public string type; public string text; }
        readonly HttpClient client;
        readonly string key,model;
        internal static int RequestsStarted;
        public OpenAiTrainerProvider(string key,string model,HttpMessageHandler handler=null)
        {
            if(string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(model) || model.Length>120 ||
                model.Any(c=>!char.IsLetterOrDigit(c) && c!='-' && c!='_' && c!='.'))
                throw new ArgumentException("A local API key and model ID are required.");
            this.key=key; this.model=model;
            client=new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect=false });
            client.Timeout=TimeSpan.FromSeconds(25);
        }
        internal static string Quote(string value)
        {
            var result=new StringBuilder("\"");
            foreach(char c in value)
            {
                if(c=='"' || c=='\\') result.Append('\\').Append(c);
                else if(c<32) result.Append("\\u").Append(((int)c).ToString("x4"));
                else result.Append(c);
            }
            return result.Append('"').ToString();
        }
        public async Task<TrainerReply> Respond(SessionContext context,string text,CancellationToken cancellation)
        {
            if(text==null || text.Length>512) throw new ArgumentException("Input length invalid.");
            var allowed=PreviewActionProfiles.For(context).Where(a=>a!="set_pace" && a!="pause" && a!="resume").ToArray();
            string choices=string.Join(",",new[]{""}.Concat(allowed).Select(Quote));
            string schema="{\"type\":\"object\",\"additionalProperties\":false,\"required\":[\"kind\",\"text\",\"action\"],\"properties\":{"+
                "\"kind\":{\"type\":\"string\",\"enum\":[\"Action\",\"Talk\",\"Clarify\",\"Refuse\"]},"+
                "\"text\":{\"type\":\"string\"},\"action\":{\"type\":\"string\",\"enum\":["+choices+"]}}}";
            string instructions=LocalTrainerProvider.Prompt(context)+"\nReturn kind,text,action. For Action choose a listed action and announce intent, never completion. Otherwise action must be empty. Keep text under 600 characters. Do not claim a physical robot is connected. Do not invent facts about prior turns: this is a stateless request.";
            string body="{\"model\":"+Quote(model)+",\"store\":false,\"max_output_tokens\":500,\"instructions\":"+Quote(instructions)+
                ",\"input\":"+Quote(text)+",\"text\":{\"format\":{\"type\":\"json_schema\",\"name\":\"trainer_reply\",\"strict\":true,\"schema\":"+schema+"}}}";
            using(var request=new HttpRequestMessage(HttpMethod.Post,"https://api.openai.com/v1/responses"))
            {
                request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
                request.Content=new StringContent(body,Encoding.UTF8,"application/json");
                Interlocked.Increment(ref RequestsStarted);
                using(var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,cancellation))
                {
                    if(!response.IsSuccessStatusCode) throw new InvalidOperationException("Provider HTTP failure "+(int)response.StatusCode);
                    using(var stream=await response.Content.ReadAsStreamAsync())
                    using(var memory=new MemoryStream())
                    {
                        var buffer=new byte[4096]; int count;
                        while((count=await stream.ReadAsync(buffer,0,buffer.Length,cancellation))>0)
                        { if(memory.Length+count>131072) throw new InvalidOperationException("Provider response too large."); memory.Write(buffer,0,count); }
                        cancellation.ThrowIfCancellationRequested();
                        return Parse(Encoding.UTF8.GetString(memory.ToArray()),allowed);
                    }
                }
            }
        }
        internal static TrainerReply Parse(string json,string[] allowed)
        {
            var envelope=JsonUtility.FromJson<Envelope>(json);
            if(envelope==null || envelope.status!="completed" || envelope.output==null) throw new FormatException("Provider response incomplete.");
            string output=null;
            foreach(var item in envelope.output)
            {
                if(item.type!="message") continue;
                if(item.content==null) throw new FormatException("Provider content missing.");
                foreach(var part in item.content)
                {
                    if(part.type!="output_text" || output!=null) throw new FormatException("Provider refusal or ambiguous output.");
                    output=part.text;
                }
            }
            if(!ProposalJson.TryParse(output,out var fields) || fields.Count!=3 || !fields.TryGetValue("kind",out var kind) ||
                !(kind is string name) || !Enum.TryParse(name,false,out TrainerReplyKind parsed) || !Enum.IsDefined(typeof(TrainerReplyKind),parsed) ||
                !fields.TryGetValue("text",out var text) || !(text is string message) || string.IsNullOrWhiteSpace(message) || message.Length>500 ||
                !fields.TryGetValue("action",out var action) || !(action is string id) ||
                (parsed==TrainerReplyKind.Action ? !allowed.Contains(id) : id!="")) throw new FormatException("Invalid provider reply.");
            return new TrainerReply(parsed,message,id==""?null:id);
        }
        public void Dispose() { client.Dispose(); }
    }
}
