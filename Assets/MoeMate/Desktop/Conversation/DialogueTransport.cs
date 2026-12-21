using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
namespace MoeMate.Desktop {
    public interface IDialogueTransport {
        Task<string> Chat(DialogueOptions options,string body,string key,CancellationToken token);
        Task<VoiceSample> Speak(DialogueOptions options,string text,string cache,CancellationToken token);
    }
    public interface IAuthenticatedSpeechTransport {
        Task<VoiceSample> Speak(DialogueOptions options,string text,string cache,string key,CancellationToken token);
    }
    internal sealed class DefaultDialogueTransport:IDialogueTransport,IAuthenticatedSpeechTransport {
        public Task<string> Chat(DialogueOptions options,string body,string key,CancellationToken token)=>DialogService.Chat(options,body,key,token);
        public Task<VoiceSample> Speak(DialogueOptions options,string text,string cache,CancellationToken token)=>DialogService.Speak(options,text,cache,token);
        public Task<VoiceSample> Speak(DialogueOptions options,string text,string cache,string key,CancellationToken token)=>DialogService.Speak(options,text,cache,token,key);
    }
    // Window-owned, memory-only histories. Service configuration and credentials are separate.
    public sealed class ConversationSessions {
        readonly Dictionary<string,Conversation> histories=new(StringComparer.Ordinal);
        public Conversation For(string identity){
            if(string.IsNullOrEmpty(identity))throw new ArgumentException("Character identity required");
            if(!histories.TryGetValue(identity,out var history))histories.Add(identity,history=new Conversation());
            return history;
        }
        public void Remove(string identity)=>histories.Remove(identity);
    }
}
