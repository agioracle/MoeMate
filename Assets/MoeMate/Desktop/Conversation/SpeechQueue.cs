using System;
using System.Collections.Generic;
namespace MoeMate.Desktop {
    // Text only; PCM is owned by the active AudioSource, never accumulated here.
    public sealed class SpeechQueue {
        public const int ChunkLimit=1400,Limit=16,TextLimit=12000;
        readonly Queue<(string owner,string text)> pending=new();
        int characters;
        public int Count=>pending.Count;
        public bool Append(string owner,string text){
            if(string.IsNullOrWhiteSpace(owner) || string.IsNullOrWhiteSpace(text) || text.Length>TextLimit-characters)return false;
            var chunks=new List<string>();int start=0;
            while(start<text.Length){
                int end=Math.Min(text.Length,start+ChunkLimit);
                if(end<text.Length){
                    if(char.IsHighSurrogate(text[end-1]))end--;
                    int boundary=text.LastIndexOfAny(new[]{'.','!','?','。','！','？','\n'},end-1,end-start);
                    if(boundary>=start+ChunkLimit/2)end=boundary+1;
                }
                chunks.Add(text.Substring(start,end-start));start=end;
            }
            if(chunks.Count>Limit-pending.Count)return false;
            foreach(var chunk in chunks){pending.Enqueue((owner,chunk));characters+=chunk.Length;}return true;
        }
        public bool Take(string owner,out string text){
            while(pending.Count>0){var next=pending.Dequeue();characters-=next.text.Length;if(next.owner==owner){text=next.text;return true;}}
            text=null;return false;
        }
        public void Clear(){pending.Clear();characters=0;}
    }
    public sealed class ServiceCredential {
        string endpoint="",value="";int protocol;
        public static void Validate(string key){
            if(key==null)return;
            if(key.Length>4096)throw new FormatException("Invalid key.");
            foreach(char ch in key)if(ch<33 || ch>126)throw new FormatException("Invalid key.");
        }
        public void Update(string address,int mode,string key,bool forget=false){
            Validate(key);
            if(forget || address!=endpoint || mode!=protocol)Clear();
            endpoint=address;protocol=mode;
            if(!forget && !string.IsNullOrEmpty(key))value=key;
        }
        public string Get(string address,int mode){if(address!=endpoint || mode!=protocol){Clear();return "";}return value;}
        public void Clear(){endpoint="";value="";protocol=0;}
    }
    public static class DialogueFeedback {
        public static string Http(int status)=>status switch {
            401=>"HTTP 401 · Check the service key",403=>"HTTP 403 · Service access denied",404=>"HTTP 404 · Check the service address and model",
            429=>"HTTP 429 · Rate limited · Retry later",_=>"HTTP "+status+" · Service request failed"};
    }
}
