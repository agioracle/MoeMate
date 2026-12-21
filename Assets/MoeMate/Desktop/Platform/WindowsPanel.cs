#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
namespace MoeMate.Desktop {
    // Basic Win32 controls are a functional fallback; macOS keeps its native panels.
    internal sealed class WindowsPanel:IDisposable {
        [DllImport("user32",CharSet=CharSet.Unicode)]static extern IntPtr CreateWindowExW(uint ex,string type,string text,uint style,int x,int y,int w,int h,IntPtr parent,IntPtr id,IntPtr module,IntPtr data);
        [DllImport("user32")]static extern bool DestroyWindow(IntPtr window);
        [DllImport("user32")]static extern bool ShowWindow(IntPtr window,int mode);
        [DllImport("user32")]static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32",CharSet=CharSet.Unicode)]static extern bool SetWindowTextW(IntPtr window,string text);
        [DllImport("user32",CharSet=CharSet.Unicode)]static extern int GetWindowTextW(IntPtr window,StringBuilder value,int max);
        [DllImport("user32",CharSet=CharSet.Unicode)]static extern IntPtr SendMessageW(IntPtr window,uint message,IntPtr wp,IntPtr lp);
        delegate IntPtr Handler(IntPtr window,uint msg,UIntPtr wp,IntPtr lp,UIntPtr id,UIntPtr arg);
        [DllImport("comctl32")]static extern bool SetWindowSubclass(IntPtr window,Handler proc,UIntPtr id,UIntPtr data);
        [DllImport("comctl32")]static extern IntPtr DefSubclassProc(IntPtr window,uint msg,UIntPtr wp,IntPtr lp);
        [DllImport("gdi32")]static extern IntPtr GetStockObject(int id);
        readonly Action<string> enqueue;
        readonly Func<string,string> localize;
        readonly Handler handler;
        readonly Dictionary<int,Action> clicks=new();
        readonly Dictionary<string,IntPtr> edits=new();
        readonly List<IntPtr> controls=new();
        IntPtr window;
        int y,next;
        string kind,loadedPersona;
        public bool Visible{get;private set;}
        public WindowsPanel(Action<string> enqueue,Func<string,string> localize){this.enqueue=enqueue;this.localize=localize;handler=Message;}
        IntPtr Message(IntPtr w,uint msg,UIntPtr wp,IntPtr lp,UIntPtr id,UIntPtr arg){
            if(msg==0x10){Hide();return IntPtr.Zero;}
            if(msg==0x111 && ((wp.ToUInt64()>>16)&0xffff)==0 && clicks.TryGetValue((int)(wp.ToUInt64()&0xffff),out var action)){action();return IntPtr.Zero;}
            return DefSubclassProc(w,msg,wp,lp);
        }
        void Hide(){if(window!=IntPtr.Zero)ShowWindow(window,0);Visible=false;}
        IntPtr Control(string type,string text,uint style,int x,int top,int width,int height,int id=0){
            var child=CreateWindowExW(type=="EDIT"?0x200u:0u,type,text,0x50000000|style,x,top,width,height,window,(IntPtr)id,IntPtr.Zero,IntPtr.Zero);
            if(child!=IntPtr.Zero){controls.Add(child);SendMessageW(child,0x30,GetStockObject(17),(IntPtr)1);}return child;
        }
        void Label(string text){Control("STATIC",text,0,14,y,476,30);y+=32;}
        void Edit(string key,string value,int height=28,bool readOnly=false){
            edits[key]=Control("EDIT",value??"",0x10000u|(height>30?0x200044u:0x80u)|(readOnly?0x800u:0),14,y,476,height);y+=height+8;
        }
        string Text(string key){var b=new StringBuilder(20001);if(edits.TryGetValue(key,out var field))GetWindowTextW(field,b,b.Capacity);return b.ToString();}
        void Button(string title,Action action){int id=++next;clicks[id]=action;Control("BUTTON",localize(title),0x10000,14,y,476,27,id);y+=31;}
        public void Show(string type,string json,int mode,IntPtr owner,int x,int top,int left,int right,int bottom){
            if(mode<0){Hide();return;}
            if(mode==6){
                if(!Visible || kind!=type || !edits.TryGetValue("persona",out var personaField))return;
                if(Text("persona")==loadedPersona){loadedPersona=(string)JObject.Parse(json)["persona"]??"";SetWindowTextW(personaField,loadedPersona);}
                return;
            }
            if(mode==0 && (!Visible || kind!=type))return;
            if(window==IntPtr.Zero){
                window=CreateWindowExW(0,"STATIC","MoeMate",0x00CF0000,Math.Max(left,Math.Min(right-530,x)),Math.Max(0,Math.Min(bottom-690,top)),530,690,owner,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
                if(window==IntPtr.Zero)return;
                if(!SetWindowSubclass(window,handler,(UIntPtr)1,UIntPtr.Zero)){DestroyWindow(window);window=IntPtr.Zero;return;}
            }
            foreach(var c in controls)DestroyWindow(c);controls.Clear();clicks.Clear();edits.Clear();next=100;y=12;kind=type;
            JToken data=string.IsNullOrEmpty(json)?new JObject():JToken.Parse(json);
            Label(localize(type=="chat"?(mode>=2?"Chat settings":"Chat"):type=="review"?"Import":"Character"));
            if(type=="chat" && mode>=2){
                var options=(JObject)data["options"]?.DeepClone()??new JObject();
                foreach(var pair in new[]{("url","Connection"),("model","Model"),("voiceUrl","Speech"),("reference","Reference audio")}){Label(localize(pair.Item2));Edit(pair.Item1,(string)options[pair.Item1]);}
                var agentMode=Control("BUTTON",localize("Local Agent"),0x10003,14,y,476,27);y+=31;
                SendMessageW(agentMode,0xf1,(IntPtr)((bool?)options["agentEnabled"]==true?1:0),IntPtr.Zero);
                loadedPersona=(string)data["persona"]??"";
                Label(localize("Persona"));Edit("persona",loadedPersona,54);
                if(data["personaConflict"] is JObject conflict){
                    Label(localize("Agent persona")+" "+(string)conflict["agent"]);
                    Button("Use local persona",()=>enqueue("dialog:"+new JObject{{"action","personaLocal"},{"persona",Text("persona")}}.ToString(Formatting.None)));
                    Button("Use Agent persona",()=>enqueue("dialog:{\"action\":\"personaAgent\"}"));
                }
                Label(localize((bool?)options["agentEnabled"]==true?"API key (saved locally)":"API key (session)")+" / "+localize("Speech key (session)"));
                edits["key"]=Control("EDIT","",0x10080,14,y,232,28);edits["speechKey"]=Control("EDIT","",0x10080,258,y,232,28);y+=36;
                foreach(string secret in new[]{"key","speechKey"})SendMessageW(edits[secret],0xcc,(IntPtr)0x25cf,IntPtr.Zero);
                Label(localize("Speech")+" (0 / 1 / 2)");Edit("voice",((int?)options["voice"]??0).ToString());
                var authorized=Control("BUTTON",localize("Authorized reference audio"),0x10003,14,y,476,27);y+=31;
                SendMessageW(authorized,0xf1,(IntPtr)((bool?)options["authorized"]==true?1:0),IntPtr.Zero);
                Button("Save",()=>{options["agentEnabled"]=SendMessageW(agentMode,0xf0,IntPtr.Zero,IntPtr.Zero)!=IntPtr.Zero;foreach(var key in new[]{"url","model","voiceUrl","reference"})options[key]=Text(key);options["voice"]=int.TryParse(Text("voice"),out int voice)?voice:-1;options["autoSpeak"]=true;options["authorized"]=SendMessageW(authorized,0xf0,IntPtr.Zero,IntPtr.Zero)!=IntPtr.Zero;enqueue("dialog:"+new JObject{{"action","save"},{"options",options},{"persona",Text("persona")},{"key",Text("key")},{"speechKey",Text("speechKey")}}.ToString(Formatting.None));});
                int forgetId=++next;clicks[forgetId]=()=>enqueue("dialog:{\"action\":\"forgetKeys\"}");Control("BUTTON",localize("Forget key"),0x10000,14,y,232,27,forgetId);
                int backId=++next;clicks[backId]=()=>{Hide();enqueue("chat");};Control("BUTTON",localize("Back"),0x10000,258,y,232,27,backId);y+=31;
            }else if(type=="chat"){
                Edit("history",string.Join("\r\n\r\n",data["lines"]?.ToObject<string[]>()??Array.Empty<string>()),280,true);
                Label((string)data["message"]??"");Edit("input",(string)data["draft"],62);
                Button("Send",()=>enqueue("dialog:"+new JObject{{"action","send"},{"input",Text("input")}}.ToString(Formatting.None)));
                Button((bool?)data["retryable"]==true?"Retry":(bool?)data["paused"]==true?"Resume":"Pause",()=>enqueue("dialog:"+new JObject{{"action",(bool?)data["retryable"]==true?"retry":(bool?)data["paused"]==true?"resume":"pause"}}.ToString(Formatting.None)));
                Button("Stop",()=>enqueue("dialog:{\"action\":\"stop\"}"));Button("Clear",()=>enqueue("dialog:{\"action\":\"clear\"}"));Button("Settings",()=>enqueue("chatSettings"));
            }else if(type=="review"){
                Edit("review",string.Join("\r\n",new[]{(string)data["name"],(string)data["format"],(string)data["author"],(string)data["license"],(string)data["hash"]}),220,true);
                string ticket=(string)data["ticket"];Button("Import",()=>{Hide();enqueue("confirmModel:"+ticket);});Button("Cancel",Hide);
            }else{
                Label((string)data["name"]??(string)data["summary"]??localize("Unavailable"));
                Button("Character library",()=>{Hide();enqueue("windowsMenu:character");});Button("Settings",()=>{Hide();enqueue("windowsMenu:settings");});Button("Back",()=>{Hide();enqueue("menu");});
            }
            ShowWindow(window,5);if(mode!=0)SetForegroundWindow(window);Visible=true;
        }
        public void Dispose(){if(window!=IntPtr.Zero)DestroyWindow(window);window=IntPtr.Zero;Visible=false;controls.Clear();clicks.Clear();edits.Clear();}
    }
}
#endif
