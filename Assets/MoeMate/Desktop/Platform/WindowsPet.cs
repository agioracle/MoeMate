#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using Newtonsoft.Json.Linq;
using System.Linq;
using UnityEngine.Rendering;

namespace MoeMate.Desktop
{
    // Own a Win32 layered popup. Unity still renders the transparent source in its original window.
    internal sealed class WindowsPet : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)] struct Point {public int x,y;}
        [StructLayout(LayoutKind.Sequential)] struct Area {public int left,top,right,bottom;}
        [StructLayout(LayoutKind.Sequential)] struct Monitor {public int size;public Area screen,work;public int flags;}
        [StructLayout(LayoutKind.Sequential)] struct Bitmap {
            public uint header;public int width,height;public ushort planes,bits;
            public uint compression,bytes;public int dx,dy;public uint used,important;
            public uint colors;
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Tray {
            public int size;public IntPtr window;public uint id,flags,callback;public IntPtr icon;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string tip;
            public uint state,mask;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)]public string info;
            public uint timeout;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)]public string title;
            public uint infoFlags;public Guid guid;public IntPtr balloon;
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct Dialog {
            public int size;public IntPtr owner,instance;public string filter;public IntPtr custom;
            public int customSize,filterIndex;public IntPtr file;public int capacity;
            public IntPtr fileTitle;public int titleLength;public string folder,title;public int flags;
            public short offset,extension;public string suffix;public IntPtr data,hook,template,reserved;public int extra,flagsEx;
        }
        delegate IntPtr Handler(IntPtr window,uint message,UIntPtr w,IntPtr l,UIntPtr id,UIntPtr data);
        [DllImport("user32",CharSet=CharSet.Unicode)] static extern uint RegisterWindowMessageW(string name);
        [DllImport("user32")] static extern IntPtr GetActiveWindow();
        [DllImport("user32")] static extern int GetWindowThreadProcessId(IntPtr window,out int pid);
        [DllImport("user32",CharSet=CharSet.Unicode)] static extern IntPtr CreateWindowExW(uint ex,string type,string name,uint style,int x,int y,int width,int height,IntPtr parent,IntPtr menu,IntPtr module,IntPtr param);
        [DllImport("user32")] static extern short GetKeyState(int key);
        [DllImport("user32")] static extern bool ShowWindow(IntPtr w,int mode);
        [DllImport("user32")] static extern bool DestroyWindow(IntPtr w);
        [DllImport("user32")] static extern bool SetWindowPos(IntPtr w,IntPtr after,int x,int y,int width,int height,uint flags);
        [DllImport("user32")] static extern bool GetCursorPos(out Point point);
        [DllImport("user32")] static extern IntPtr SetCapture(IntPtr w);
        [DllImport("user32")] static extern bool ReleaseCapture();
        [DllImport("user32")] static extern IntPtr MonitorFromPoint(Point point,int flags);
        [DllImport("user32")] static extern bool GetMonitorInfoW(IntPtr display,ref Monitor info);
        [DllImport("user32")] static extern IntPtr CreatePopupMenu();
        [DllImport("user32",CharSet=CharSet.Unicode)] static extern bool AppendMenuW(IntPtr menu,uint flags,UIntPtr id,string text);
        [DllImport("user32")] static extern int TrackPopupMenu(IntPtr menu,uint flags,int x,int y,int reserved,IntPtr owner,IntPtr rect);
        [DllImport("user32")] static extern bool DestroyMenu(IntPtr menu);
        [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr w);
        [DllImport("user32")] static extern IntPtr LoadIconW(IntPtr instance,IntPtr resource);
        [DllImport("shell32",CharSet=CharSet.Unicode)] static extern bool Shell_NotifyIconW(int op,ref Tray tray);
        [DllImport("comctl32")] static extern bool SetWindowSubclass(IntPtr w,Handler proc,UIntPtr id,UIntPtr arg);
        [DllImport("comctl32")] static extern bool RemoveWindowSubclass(IntPtr w,Handler proc,UIntPtr id);
        [DllImport("comctl32")] static extern IntPtr DefSubclassProc(IntPtr w,uint msg,UIntPtr wp,IntPtr lp);
        [DllImport("comdlg32",CharSet=CharSet.Unicode)] static extern bool GetOpenFileNameW(ref Dialog dialog);
        [DllImport("gdi32")] static extern IntPtr CreateCompatibleDC(IntPtr source);
        [DllImport("gdi32")] static extern IntPtr CreateDIBSection(IntPtr dc,ref Bitmap bitmap,uint usage,out IntPtr pixels,IntPtr section,uint offset);
        [DllImport("gdi32")] static extern IntPtr SelectObject(IntPtr dc,IntPtr bitmap);
        [DllImport("gdi32")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("user32")] static extern bool UpdateLayeredWindow(IntPtr w,IntPtr dst,ref Point pos,ref Point size,IntPtr source,ref Point offset,uint key,ref uint blend,uint flags);
        [DllImport("kernel32")] static extern IntPtr GetModuleHandleW(IntPtr name);

        IntPtr player,window,dc,dib,original,pixels;
        readonly Handler handler;
        readonly uint taskbarMessage=RegisterWindowMessageW("TaskbarCreated");
        readonly Queue<string> actions=new();
        Point origin,size,press,start,previous;
        Area area;
        Tray tray;
        bool composing;
        bool dragging,down,menuRequested,visible,pending,disposed,hidden,hasTray,pinned;
        int[] buffer;
        float lastFrame,lastInput;
        Settings config;
        string menuJson,menuSection;
        WindowsPanel panel;
        public bool PanelVisible=>panel?.Visible==true;
        public bool AudioAllowed {
            get {
                if(config==null)return false;
                if(config.dance.allowedApps.Count==0)return true;
                foreach(string name in config.dance.allowedApps){
                    try{
                        var found=System.Diagnostics.Process.GetProcessesByName(System.IO.Path.GetFileNameWithoutExtension(name));
                        bool any=found.Length>0;foreach(var process in found)process.Dispose();if(any)return true;
                    }catch(ArgumentException){}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
                }
                return false;
            }
        }
        public void MenuData(string json)=>menuJson=json;
        public void RequestMenu(string section=null){menuSection=section;menuRequested=true;}
        public bool Command(int id){
            switch(id){
                case 1:case 14:RequestMenu();return true;
                case 2:return Choose("import");case 12:return Choose("pickGlb");
                case 3:Reveal();return true;
                case 8:case 10:case 13:down=dragging=false;ReleaseCapture();return true;
                default:return false;
            }
        }
        public void Content(string type,string json,int mode){
            panel??=new WindowsPanel(a=>actions.Enqueue(a),k=>Words.Translate(Words.Read(config?.language??"en"),k));
            int x=origin.x+size.x+12;if(x+530>area.right)x=origin.x-542;
            panel.Show(type,json,mode,window,x,origin.y,area.left,area.right,area.bottom);
        }
        public readonly WindowsMeter Audio=new WindowsMeter();
        public WindowsPet(){handler=Message;}
        public bool Attach(int x,int y){
            player=GetActiveWindow();
            if(player==IntPtr.Zero)player=System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle;
            if(player==IntPtr.Zero)return false;
            GetWindowThreadProcessId(player,out int owner);
            if(owner!=System.Diagnostics.Process.GetCurrentProcess().Id)return false;
            size=new Point{x=Screen.width,y=Screen.height};
            origin=new Point{x=x,y=y};
            Place(x==int.MinValue);
            window=CreateWindowExW(0x80080,"STATIC","MoeMate",0x80000100,origin.x,origin.y,size.x,size.y,
                IntPtr.Zero,IntPtr.Zero,GetModuleHandleW(IntPtr.Zero),IntPtr.Zero);
            if(window==IntPtr.Zero || !SetWindowSubclass(window,handler,(UIntPtr)1,UIntPtr.Zero))return false;
            dc=CreateCompatibleDC(IntPtr.Zero);
            if(dc==IntPtr.Zero)return false;
            var bitmap=new Bitmap{header=40,width=size.x,height=size.y,planes=1,bits=32};
            dib=CreateDIBSection(dc,ref bitmap,0,out pixels,IntPtr.Zero,0);
            if(dib==IntPtr.Zero || pixels==IntPtr.Zero)return false;
            original=SelectObject(dc,dib);
            buffer=new int[checked(size.x*size.y)];
            tray=new Tray{size=Marshal.SizeOf<Tray>(),window=window,id=1,flags=7,callback=0x8123,tip="MoeMate",icon=LoadIconW(IntPtr.Zero,(IntPtr)32512)};
            hasTray=Shell_NotifyIconW(0,ref tray);
            return true;
        }
        public void Configure(Settings settings){
            config=settings;pinned=settings.pinned;
            SetWindowPos(window,(IntPtr)(pinned?-1:-2),0,0,0,0,0x13);
        }
        void Place(bool center){
            var point=new Point{x=origin.x+size.x/2,y=origin.y+size.y/2};
            if(center)GetCursorPos(out point);
            Monitor monitor=new Monitor{size=Marshal.SizeOf<Monitor>()};
            if(!GetMonitorInfoW(MonitorFromPoint(point,2),ref monitor))return;
            area=monitor.work;
            if(center){origin.x=(area.left+area.right-size.x)/2;origin.y=area.bottom-size.y;}
            origin.x=Math.Clamp(origin.x,area.left,Math.Max(area.left,area.right-size.x));
            origin.y=Math.Clamp(origin.y,area.top,Math.Max(area.top,area.bottom-size.y));
        }
        void SavePosition()=>actions.Enqueue("pos:"+origin.x+","+origin.y);
        public float Walk(float distance){
            int x=origin.x;
            origin.x+=(int)Math.Round(distance);Place(false);
            return origin.x-x;
        }
        void Reveal(){
            hidden=false;
            Place(true);ShowWindow(window,4);SavePosition();
        }
        IntPtr Message(IntPtr w,uint msg,UIntPtr wp,IntPtr lp,UIntPtr id,UIntPtr data){
            if(taskbarMessage!=0 && msg==taskbarMessage){
                hasTray=Shell_NotifyIconW(0,ref tray);
                if(!hasTray && hidden)Reveal();
                return IntPtr.Zero;
            }
            if(msg==0x10d)composing=true;
            if(msg==0x10e)composing=false;
            if(msg==0x100 && !composing && (GetKeyState(0x11)&0x8000)==0 && (GetKeyState(0x12)&0x8000)==0 && (GetKeyState(0x5b)&0x8000)==0 && (GetKeyState(0x5c)&0x8000)==0){
                if(DesktopHotkeys.TryResolve((char)wp.ToUInt32(),out var action)){
                    if(action=="menu" || action=="wheel"){menuRequested=true;return IntPtr.Zero;}
                    if(action.StartsWith("prop:",StringComparison.Ordinal) || action=="walkLeft" || action=="walkRight" || action=="sleep" || action=="wake" || action=="nextPose" || action=="smile"){
                        if((lp.ToInt64()&(1L<<30))==0)actions.Enqueue(action);
                        return IntPtr.Zero;
                    }
                }
            }
            switch(msg){
                case 0x8123:
                    if(lp.ToInt64()==0x202)Reveal();
                    if(lp.ToInt64()==0x205)menuRequested=true;
                    return IntPtr.Zero;
                case 0x7e:Place(false);return IntPtr.Zero;
                case 0x201:
                    GetCursorPos(out press);start=origin;down=true;SetCapture(w);return IntPtr.Zero;
                case 0x202:
                    if(down){if(dragging)SavePosition();else actions.Enqueue("touch");}
                    down=dragging=false;ReleaseCapture();return IntPtr.Zero;
                case 0x215:down=dragging=false;break;
                case 0x205:menuRequested=true;return IntPtr.Zero;
                case 0x10:actions.Enqueue("quit");return IntPtr.Zero;
            }
            return DefSubclassProc(w,msg,wp,lp);
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct Browse {public IntPtr owner,root,display;public string title;public uint flags;public IntPtr callback,param;public int image;}
        [DllImport("shell32",CharSet=CharSet.Unicode)]static extern IntPtr SHBrowseForFolderW(ref Browse browse);
        [DllImport("shell32",CharSet=CharSet.Unicode)]static extern bool SHGetPathFromIDListW(IntPtr item,System.Text.StringBuilder path);
        public bool Choose(string action){
            if(!DesktopFileRequest.TryCreate(action,out var request))return false;
            if(request.Directory){
                var browse=new Browse{owner=window,title="MoeMate",flags=1,display=Marshal.AllocHGlobal(520)};
                IntPtr item=IntPtr.Zero;
                try{item=SHBrowseForFolderW(ref browse);var path=new System.Text.StringBuilder(260);if(item!=IntPtr.Zero && SHGetPathFromIDListW(item,path))actions.Enqueue(request.Prefix+path);}
                finally{if(item!=IntPtr.Zero)Marshal.FreeCoTaskMem(item);Marshal.FreeHGlobal(browse.display);}
                return true;
            }
            var dialog=new Dialog{size=Marshal.SizeOf<Dialog>(),owner=window,filter=action.StartsWith("media:",StringComparison.Ordinal)?"Audio\0*.wav;*.mp3;*.ogg;*.aif;*.aiff\0\0":request.Filter,capacity=32768,flags=0x1808,file=Marshal.AllocHGlobal(65536)};
            try{Marshal.WriteInt16(dialog.file,0);if(GetOpenFileNameW(ref dialog))actions.Enqueue(request.Prefix+Marshal.PtrToStringUni(dialog.file));}
            finally{Marshal.FreeHGlobal(dialog.file);}return true;
        }
        void Menu(Point cursor){
            var popup=CreatePopupMenu();
            if(popup==IntPtr.Zero)return;
            var commands=new List<string>{null};
            var words=Words.Read(config.language);
            string L(string key)=>Words.Translate(words,key);
            void Add(string name,string op,bool check=false){
                AppendMenuW(popup,check?8u:0u,(UIntPtr)commands.Count,L(name).Replace("&","&&"));
                commands.Add(op);
            }
            try{
                Add("Import VRM…","pick");Add("Chat","chat");Add("Chat settings","chatSettings");Add((string)(string.IsNullOrEmpty(menuJson)?null:JObject.Parse(menuJson)["builtinName"])??(UnityHost.AvatarFactory.IsAvailable("vrm")?"Orbit":"Puff"),"demo",config.selected==null);
                var library=CreatePopupMenu();
                if(library!=IntPtr.Zero){
                    foreach(var entry in config.library){
                        AppendMenuW(library,entry.id==config.selected?8u:0u,(UIntPtr)commands.Count,(entry.name??entry.id).Replace("&","&&"));
                        commands.Add("select:"+entry.id);
                    }
                    AppendMenuW(popup,0x10,(UIntPtr)(ulong)library.ToInt64(),L("Characters"));
                }
                if(!string.IsNullOrEmpty(menuJson)){
                    var rows=(JArray)JObject.Parse(menuJson)["rows"];
                    void Append(IntPtr parent,JToken row,int depth){
                        if(depth>8)return;
                        string title=(string)row["title"]??"",op=(string)row["action"];
                        if((bool?)row["literal"]!=true)title=L(title);
                        if(row["children"] is JArray children && children.Count>0){
                            var sub=CreatePopupMenu();if(sub==IntPtr.Zero)return;
                            foreach(var child in children)Append(sub,child,depth+1);
                            AppendMenuW(parent,0x10,(UIntPtr)(ulong)sub.ToInt64(),title.Replace("&","&&"));
                        }else{
                            bool supported=WindowsEntryPoints.Supported(op);
                            AppendMenuW(parent,(supported?0u:1u)|((bool?)row["checked"]==true?8u:0u),(UIntPtr)commands.Count,title.Replace("&","&&")+(supported?"":" · "+L("Unavailable")));
                            commands.Add(op);
                        }
                    }
                    foreach(var section in rows.GroupBy(row=>(string)row["section"])){
                        if(menuSection!=null && section.Key!=menuSection)continue;
                        var sub=CreatePopupMenu();if(sub==IntPtr.Zero)continue;
                        foreach(var row in section)Append(sub,row["node"],0);
                        AppendMenuW(popup,0x10,(UIntPtr)(ulong)sub.ToInt64(),L(section.Key=="character"?"Characters":section.Key=="settings"?"Settings":section.Key=="desktop"?"Desktop":section.Key=="dance"?"Dance":section.Key=="props"?"Props":section.Key));
                    }
                    menuSection=null;
                }
                Add("Strawberry cake    C","prop:Cake");Add("Bouncy ball    B","prop:Ball");Add("Put away    Esc","prop:None");
                Add("Smile    H","smile");Add("Next pose    N","nextPose");Add("Walk left    A","walkLeft");Add("Walk right    D","walkRight");
                Add("Sleep    S","sleep");Add("Wake    W","wake");Add("Manual dance","dance:manual");Add("Stop","dance:stop");
                Add("Listen to system audio","dance:listen",Audio.Enabled);
                Add("Track pointer","track",config.tracking);Add("Lock position","lock",config.locked);Add("Always on top","pin",pinned);
                if(hasTray)Add(hidden?"Show":"Hide",hidden?"show":"hide");
                Add("Find companion","show");Add("Quit MoeMate","quit");
                SetForegroundWindow(window);
                int choice=TrackPopupMenu(popup,0x102,cursor.x,cursor.y,0,window,IntPtr.Zero);
                if(choice<1 || choice>=commands.Count)return;
                var op=commands[choice];
                if(DesktopFileRequest.TryCreate(op,out _))Choose(op);
                else if(op=="hide"){hidden=true;ShowWindow(window,0);}
                else if(op=="show")Reveal();
                else if(ActionRequest.TryParse(op,out _))actions.Enqueue(op);
            }finally{DestroyMenu(popup);}
        }
        public void Notice(string text,bool alert){
            if(!hasTray)return;
            tray.flags=0x17;tray.title="MoeMate";tray.info=text.Length>255?text.Substring(0,255):text;tray.infoFlags=0x10;
            Shell_NotifyIconW(1,ref tray);tray.flags=7;tray.info="";
        }
        public string Poll(float[] state){
            GetCursorPos(out Point p);
            if(menuRequested && config!=null){menuRequested=false;Menu(p);}
            int dx=p.x-press.x,dy=p.y-press.y;
            if(down && config!=null && !config.locked && (dragging || Math.Abs(dx)+Math.Abs(dy)>4)){
                dragging=true;origin.x=start.x+dx;origin.y=start.y+dy;
            }else if(!down)Place(false);
            float x=(p.x-origin.x)/(float)size.x,y=1-(p.y-origin.y)/(float)size.y;
            if(x!=state[0] || y!=state[1] || down)lastInput=Time.unscaledTime;
            state[62]=dragging?origin.x-previous.x:0;state[63]=dragging?previous.y-origin.y:0;previous=origin;
            state[0]=x;state[1]=y;state[2]=dragging?1:0;state[4]=hidden?1:0;
            state[64]=PanelVisible?2:0;
            state[60]=origin.x-area.left;state[61]=area.right-size.x-origin.x;
            state[68]=Time.unscaledTime-lastInput;
            return actions.Count==0?null:actions.Dequeue();
        }
        public void Present(RenderTexture image){
            if(pending || hidden || image.width!=size.x || image.height!=size.y || Time.unscaledTime-lastFrame<.016f)return;
            lastFrame=Time.unscaledTime;pending=true;
            AsyncGPUReadback.Request(image,0,TextureFormat.RGBA32,Draw);
        }
        void Draw(AsyncGPUReadbackRequest request){
            pending=false;
            if(disposed || hidden || request.hasError)return;
            var colors=request.GetData<Color32>();
            if(colors.Length!=buffer.Length)return;
            bool solid=false;
            for(int i=0;i<buffer.Length;i++){
                var c=colors[i];int a=c.a<26?0:c.a;
                if(a!=0)solid=true;
                buffer[i]=(a<<24)|((c.r*a/255)<<16)|((c.g*a/255)<<8)|(c.b*a/255);
            }
            if(!solid && !visible)return;
            Marshal.Copy(buffer,0,pixels,buffer.Length);
            uint blend=0x01ff0000;
            var zero=new Point();
            if(!UpdateLayeredWindow(window,IntPtr.Zero,ref origin,ref size,dc,ref zero,0,ref blend,2))return;
            if(!visible){ShowWindow(window,4);ShowWindow(player,0);visible=true;}
        }
        public void Dispose(){
            if(disposed)return;
            disposed=true;panel?.Dispose();Audio.Dispose();
            if(hasTray)Shell_NotifyIconW(2,ref tray);
            if(window!=IntPtr.Zero){RemoveWindowSubclass(window,handler,(UIntPtr)1);DestroyWindow(window);}
            if(original!=IntPtr.Zero)SelectObject(dc,original);
            if(dib!=IntPtr.Zero)DeleteObject(dib);
            if(dc!=IntPtr.Zero)DeleteDC(dc);
        }
    }
}
#endif
