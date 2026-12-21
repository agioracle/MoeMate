using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MoeMate.Desktop
{
    public sealed class GameNotice
    {
        public string Label,Entity,Biome,Player,Distance;
        public string Expand(string text)
        {
            string Field(string key)=>key switch{
                "entity"=>Entity,"biome"=>Biome,"player"=>Player,"distance"=>Distance,_=>null};
            string line=System.Text.RegularExpressions.Regex.Replace(text,@"[<{](entity|biome|player|distance)[>}]",
                m=>Field(m.Groups[1].Value.ToLowerInvariant())??"—",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            return line.Length>180?line.Substring(0,char.IsHighSurrogate(line[179])?179:180):line;
        }
        public string Default(string label)
        {
            if(Label=="New biome!" && Biome!=null)return label+"  "+Biome;
            if(Label=="Watch out for mobs!" && Entity!=null)return label+"  "+Entity+(Distance==null?"":" · "+Distance+" m");
            return label;
        }
    }
    public sealed class SocialLinks : IDisposable
    {
        Socket udp;
        readonly byte[] packet=new byte[1025];
        float next;
        CancellationTokenSource presence;
        volatile string activity="Idle";
        volatile string discordStatus="";
        string udpStatus="";
        public string Status=>udpStatus+" "+discordStatus;
        public static string Notice(string data)=>ParseGame(data)?.Label;
        public static GameNotice ParseGame(string data)
        {
            if(string.IsNullOrEmpty(data) || Encoding.UTF8.GetByteCount(data)>1024)return null;
            try{
                using var reader=new JsonTextReader(new StringReader(data)){MaxDepth=3};
                var obj=JObject.Load(reader,new JsonLoadSettings{DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error});
                if(reader.Read() || obj["type"]?.Type!=JTokenType.String)return null;
                string label=(string)obj["type"] switch{
                    "mob_proximity"=>"Watch out for mobs!", "day_start" or "time_day"=>"Good morning!",
                    "night_start" or "time_night"=>"Night is falling.", "low_health"=>"Time to heal!",
                    "low_hunger"=>"Grab a snack!", "death" or "player_death" or "you_died"=>"Try again!",
                    "rain_start" or "weather_rain_start" or "rain"=>"It's raining.",
                    "drowning" or "low_air" or "air_low"=>"Swim up!",
                    "sleep" or "sleep_start" or "player_sleep"=>"Good night!",
                    "crafting" or "crafted" or "crafted_item"=>"Nice craft!", "eat"=>"Enjoy your meal!",
                    "kill_confirm"=>"Well played!", "biome_discovery"=>"New biome!", _=>null};
                if(label==null)return null;
                string Clean(string key){
                    if(obj[key]?.Type!=JTokenType.String)return null;
                    string value=((string)obj[key]).Trim();
                    if(value.Length<1 || value.Length>48)return null;
                    foreach(char ch in value)if(!(char.IsLetterOrDigit(ch) || " .:_-".Contains(ch)))return null;
                    return value;
                }
                var fields=new GameNotice{Label=label,Entity=Clean("name")??Clean("id"),Player=Clean("player"),Biome=Clean("biome")};
                if(obj["distance"]?.Type==JTokenType.Float || obj["distance"]?.Type==JTokenType.Integer){
                    if(double.TryParse(obj["distance"].ToString(Formatting.None),System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture,out double value) && value>=0 && value<=100000)
                        fields.Distance=value.ToString("0.#",System.Globalization.CultureInfo.InvariantCulture);
                }
                return fields;
            }catch(JsonException){return null;}
        }
        internal static string Chinese(string text)=>text switch{
            "Watch out for mobs!"=>"小心怪物！","Good morning!"=>"早安！","Night is falling."=>"天黑了。",
            "Time to heal!"=>"快补血！","Grab a snack!"=>"吃点东西吧！","Try again!"=>"再试一次！",
            "It's raining."=>"下雨了。","Swim up!"=>"快浮上水面！","Good night!"=>"晚安！",
            "Nice craft!"=>"合成成功！","Enjoy your meal!"=>"慢慢吃！","Well played!"=>"打得漂亮！",_=>"新群系！"};
        public void Configure(DialogueOptions options,bool qa)
        {
            Dispose();next=0;discordStatus=udpStatus="";
            if(options.minecraft){
                try{
                    udp=new Socket(AddressFamily.InterNetwork,SocketType.Dgram,ProtocolType.Udp);
                    udp.Bind(new IPEndPoint(IPAddress.Loopback,32145));udp.Blocking=false;
                    udpStatus="UDP 32145";
                }catch(SocketException){udp?.Dispose();udp=null;udpStatus="UDP unavailable";}
            }
            if(options.discord){
                presence=new CancellationTokenSource();
                var token=presence.Token;
                string dir=qa?Path.Combine(Path.GetTempPath(),"MoeMateDesktopQA"):Path.GetTempPath();
                discordStatus="Connecting…";
                _=Task.Run(()=>Publish(dir,options.client,token));
            }
        }
        static readonly UTF8Encoding Strict=new(false,true);
        public string Tick(Activity state,float now)=>TickGame(state,now)?.Label;
        public GameNotice TickGame(Activity state,float now)
        {
            if(presence!=null)activity=state.ToString();
            if(udp==null)return null;
            try{
                for(int i=0;i<8 && udp.Poll(0,SelectMode.SelectRead);i++){
                    int count=udp.Receive(packet);
                    if(count>1024 || now<next)continue;
                    var label=ParseGame(Strict.GetString(packet,0,count));
                    if(label==null)continue;
                    next=now+10;return label;
                }
            }catch(SocketException){}catch(DecoderFallbackException){}
            return null;
        }

        sealed class LocalSocket : EndPoint
        {
            readonly byte[] path;
            public LocalSocket(string name){path=Encoding.UTF8.GetBytes(name);}
            public override AddressFamily AddressFamily=>AddressFamily.Unix;
            public override SocketAddress Serialize(){
                var a=new SocketAddress(AddressFamily.Unix,path.Length+3);
                for(int i=0;i<path.Length;i++)a[i+2]=path[i];
                return a;
            }
        }
        static void Write(BinaryWriter writer,int op,object obj){
            var data=Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(obj));
            writer.Write(op);writer.Write(data.Length);writer.Write(data);writer.Flush();
        }
        static JObject Read(BinaryReader reader,BinaryWriter writer){
            int op=reader.ReadInt32(),length=reader.ReadInt32();
            if(length<2 || length>65536 || op==2)throw new IOException();
            var data=JObject.Parse(Strict.GetString(reader.ReadBytes(length)));
            if(op==3)Write(writer,4,data);
            if((string)data["evt"]=="ERROR")throw new IOException();
            return data;
        }
        void Publish(string dir,string id,CancellationToken token)
        {
            int pid=System.Diagnostics.Process.GetCurrentProcess().Id;
            while(!token.IsCancellationRequested){
                for(int index=0;index<10 && !token.IsCancellationRequested;index++){
                    try{
                        using var socket=new Socket(AddressFamily.Unix,SocketType.Stream,ProtocolType.Unspecified);
                        socket.ReceiveTimeout=socket.SendTimeout=1500;
                        socket.Connect(new LocalSocket(Path.Combine(dir,"discord-ipc-"+index)));
                        using var stream=new NetworkStream(socket);
                        using var writer=new BinaryWriter(stream);
                        using var reader=new BinaryReader(stream);
                        Write(writer,0,new{v=1,client_id=id});
                        if((string)Read(reader,writer)["evt"]!="READY")continue;
                        void Set(object value)=>Write(writer,1,new{cmd="SET_ACTIVITY",nonce=Guid.NewGuid().ToString(),args=new{pid,activity=value}});
                        string sent=null;
                        var timer=System.Diagnostics.Stopwatch.StartNew();
                        while(!token.IsCancellationRequested){
                            if(sent==null || (activity!=sent && timer.ElapsedMilliseconds>=5000)){
                                sent=activity;Set(new{details="MoeMate",state=sent});timer.Restart();
                            }
                            if(socket.Poll(0,SelectMode.SelectRead)){
                                if((string)Read(reader,writer)["cmd"]=="SET_ACTIVITY" && !token.IsCancellationRequested)discordStatus="Discord connected";
                            }
                            token.WaitHandle.WaitOne(200);
                        }
                        Set(null);
                    }catch(Exception){if(!token.IsCancellationRequested)discordStatus="Discord offline";}
                }
                token.WaitHandle.WaitOne(10000);
            }
        }
        public void Dispose(){
            udp?.Dispose();udp=null;
            presence?.Cancel();presence=null;
        }
    }
}
