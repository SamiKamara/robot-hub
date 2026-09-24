using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace RobotHub
{
    public static class OpenAiProviderChecks
    {
        sealed class FakeHttp : HttpMessageHandler
        {
            public HttpStatusCode Status=HttpStatusCode.OK;
            public string Body;
            public int Calls;
            public bool RequestValid;
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellation)
            {
                cancellation.ThrowIfCancellationRequested(); Calls++;
                string body=await request.Content.ReadAsStringAsync();
                RequestValid=request.RequestUri.AbsoluteUri=="https://api.openai.com/v1/responses" &&
                    request.Headers.Authorization.Scheme=="Bearer" && request.Headers.Authorization.Parameter=="test-key" &&
                    body.Contains("\"store\":false") && body.Contains("\"strict\":true") && body.Contains("json_schema") &&
                    body.Contains("reachy-preview-v1") && !body.Contains("test-key");
                return new HttpResponseMessage(Status) { Content=new StringContent(Body ?? "ignored") };
            }
        }
        static string Envelope(string value) => "{\"status\":\"completed\",\"output\":[{\"type\":\"message\",\"content\":[{\"type\":\"output_text\",\"text\":"+OpenAiTrainerProvider.Quote(value)+"}]}]}";
        static void Check(bool condition,string message) { if(!condition) throw new Exception("OpenAI offline: "+message); }
        public static void Run()
        {
            var context=new SessionContext("reachy","personal-trainer","local",Backend.Simulated);
            var http=new FakeHttp { Body=Envelope("{\"kind\":\"Action\",\"text\":\"I will show the elbow preview.\",\"action\":\"elbow-preset\"}") };
            using(var provider=new OpenAiTrainerProvider("test-key","test-model",http))
            {
                var reply=provider.Respond(context,"demo",CancellationToken.None).GetAwaiter().GetResult();
                Check(reply.Action=="elbow-preset" && http.RequestValid && http.Calls==1,"request/response shape");
                http.Status=HttpStatusCode.Unauthorized;
                bool failed=false;
                try { provider.Respond(context,"demo",CancellationToken.None).GetAwaiter().GetResult(); }
                catch(InvalidOperationException e) { failed=e.Message=="Provider HTTP failure 401"; }
                Check(failed && http.Calls==2,"sanitized error/no retry");
                var cancel=new CancellationTokenSource(); cancel.Cancel();
                failed=false;
                try { provider.Respond(context,"demo",cancel.Token).GetAwaiter().GetResult(); }
                catch(OperationCanceledException) { failed=true; }
                Check(failed && http.Calls==2,"cancelled request sent");
            }
            foreach(string bad in new[]{"{\"status\":\"incomplete\",\"output\":[]}",
                Envelope("{\"kind\":\"Action\",\"text\":\"Move\",\"action\":\"right\"}"),
                Envelope("{\"kind\":\"Talk\",\"text\":\"Hi\",\"action\":\"elbow-preset\"}"),
                Envelope("{\"kind\":\"Talk\",\"text\":\"Hi\",\"action\":\"\",\"extra\":1}"),
                "{\"status\":\"completed\",\"output\":[{\"type\":\"message\",\"content\":[{\"type\":\"refusal\"}]}]}"})
            {
                bool rejected=false;
                try { OpenAiTrainerProvider.Parse(bad,new[]{"elbow-preset"}); }
                catch(FormatException) { rejected=true; }
                Check(rejected,"untrusted result accepted");
            }
            Debug.Log("HUB_OPENAI_OFFLINE_PASS: fake HTTP only; no API credentials or live request.");
        }
    }
}
