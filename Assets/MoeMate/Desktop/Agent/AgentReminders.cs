using System;
using System.IO;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
namespace MoeMate.Desktop
{
    public static class AgentReminders
    {
        public static Task<string> Execute(Reminders clock,Func<bool> save,long now,string owner,string name,JObject input,string callId)
        {
            if(name=="list_reminders")return Task.FromResult(JsonConvert.SerializeObject(clock.items));
            if(name!="start_timer")throw new ArgumentException("Unsupported companion tool");
            if(input["seconds"]?.Type!=JTokenType.Integer || input["message"]?.Type!=JTokenType.String)
                throw new ArgumentException("seconds and message required");
            int seconds=input.Value<int>("seconds");string text=input.Value<string>("message");
            if(seconds<1 || seconds>86400 || text.Length>120 || string.IsNullOrWhiteSpace(callId))
                throw new ArgumentException("Invalid timer");
            // Store the operation identity with the existing reminder for idempotence across restarts.
            using var sha=System.Security.Cryptography.SHA256.Create();
            string id=BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(owner+"\n"+callId))).Replace("-","").Substring(0,32).ToLowerInvariant();
            var saved=clock.Find(id);
            if(saved!=null)return Task.FromResult(JsonConvert.SerializeObject(saved));
            var item=new ClockEntry{id=id,timer=true,seconds=seconds,text=text};item.Normalize();item.Restart(now);
            clock.items.Add(item);
            if(!save()){clock.items.Remove(item);throw new IOException("Reminder was not saved");}
            return Task.FromResult(JsonConvert.SerializeObject(item));
        }
    }
}
