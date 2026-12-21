using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;
using UnityEditor;
using UnityEngine;

namespace MoeMate.Creator
{
    [Serializable]
    public class Submission
    {
        public string op, path, kind, output, expected;
        public string id="studio.example", version="1.0.0", author="", source="", license="";
        public string bone="Head", @event="hello";
        public bool rights;
    }

    [Serializable]
    public class Inspection
    {
        public string id, version, kind, format, complexity, sha256, preview;
        public int rules,files,meshes, materials, triangles, bones, springs, animations, channels, rate;
        public float duration;
        public long bytes;

        public Texture2D Thumbnail()
        {
            // Only read generated points. No external font, image or URL resolution.
            var svg=Encoding.UTF8.GetString(Convert.FromBase64String(preview));
            var doc=XDocument.Parse(svg);
            var pixels=new Color32[256*220];
            Array.Fill(pixels,new Color32(23,33,57,255));
            foreach(var point in doc.Root.Elements(doc.Root.Name.Namespace+"g").Elements(doc.Root.Name.Namespace+"circle")){
                int x=(int)(float)point.Attribute("cx"),y=219-(int)(float)point.Attribute("cy");
                if(x<1 || x>=255 || y<1 || y>=219)continue;
                for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++)pixels[(y+j)*256+x+i]=new Color32(125,227,213,255);
            }
            var texture=new Texture2D(256,220,TextureFormat.RGBA32,false){hideFlags=HideFlags.HideAndDontSave};
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }
    }

    public static class PackTool
    {
        public static async Task<Inspection> Run(Submission job)
        {
            var script=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"Tools","moepack.py");
            if(!File.Exists(script))throw new FileNotFoundException("Tools/moepack.py",script);
            var json=JsonUtility.ToJson(job);
            var python=Application.platform==RuntimePlatform.OSXEditor?"/usr/bin/python3":
                Application.platform==RuntimePlatform.WindowsEditor?"python.exe":"python3";
            var result=await Task.Run(()=>{
                using var tool=new Process{StartInfo=new ProcessStartInfo(python,"-I -B -X utf8 \""+script+"\" studio"){
                    UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,
                    RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
                }};
                tool.Start();
                var output=tool.StandardOutput.ReadToEndAsync();
                var failure=tool.StandardError.ReadToEndAsync();
                byte[] input=Encoding.UTF8.GetBytes(json);
                tool.StandardInput.BaseStream.Write(input,0,input.Length);
                tool.StandardInput.Close();
                if(!tool.WaitForExit(60000)){tool.Kill();throw new TimeoutException("Pack validator timed out");}
                if(tool.ExitCode!=0)throw new InvalidDataException(failure.Result.Trim());
                return output.Result;
            });
            return JsonUtility.FromJson<Inspection>(result);
        }
    }

    public sealed class PackStudio : EditorWindow
    {
        static readonly string[] Kinds={"model","motion","accessory","garment","voice"};
        static readonly string[] Extensions={"vrm","vrma","glb","glb","wav"};
        static readonly string[] Bones="Head Neck Chest Spine Hips LeftHand RightHand LeftFoot RightFoot LeftShoulder RightShoulder".Split(' ');
        static readonly string[] Events="hello head hand left right shoulder drag release food toy sleep wake dance seat walk idle bubbleOpen bubbleClose randomStream alarm alarmStream chat chatStream minecraft minecraftStream menuStartup menuOpen menuClose menuButton menuToggle menuSlider menuDropdown".Split(' ');
        readonly Submission form=new Submission();
        int selection=2;
        Texture2D thumbnail;
        Inspection info;
        bool working;
        string message;
        MessageType severity;
        Vector2 scroll;

        [MenuItem("MoeMate/Creator Studio")]
        public static void Open()=>GetWindow<PackStudio>("MoeMate · 创作").minSize=new Vector2(380,510);
        void ResetSource(){
            if(thumbnail)DestroyImmediate(thumbnail);
            info=null;form.rights=false;form.path=null;form.expected=null;message=null;
        }
        void OnDisable()=>ResetSource();
        async void Submit(bool export,string path){
            working=true;message=null;
            try{
                if(export){form.op="export";form.output=path;}
                else{ResetSource();form.op="inspect";form.kind=Kinds[selection];form.path=path;}
                var result=await PackTool.Run(form);
                if(!this)return;
                if(export){message="已导出 "+result.id+"  ·  "+path;severity=MessageType.Info;form.rights=false;}
                else{thumbnail=result.Thumbnail();info=result;form.expected=result.sha256;}
            }catch(Exception error){message=error.Message;severity=MessageType.Error;}
            finally{working=false;if(this)Repaint();}
        }
        void OnGUI(){
            scroll=EditorGUILayout.BeginScrollView(scroll);
            using(new EditorGUI.DisabledScope(working)){
                EditorGUILayout.LabelField("01   选择内容",EditorStyles.boldLabel);
                int next=GUILayout.Toolbar(selection,new[]{"VRM","VRMA","饰品","服装","语音"});
                if(next!=selection){selection=next;ResetSource();}
                if(GUILayout.Button(working?"检查中…":"打开并检查  ·  ."+Extensions[selection],GUILayout.Height(30))){
                    var file=EditorUtility.OpenFilePanel("检查内容","",Extensions[selection]);
                    if(file.Length>0)Submit(false,file);
                }
                if(selection==4 && GUILayout.Button("打开完整语音包 · voices.json")){
                    var file=EditorUtility.OpenFilePanel("voices.json","","json");
                    if(file.Length>0)Submit(false,file);
                }
                if(info!=null){
                    EditorGUILayout.SelectableLabel(form.path,EditorStyles.miniLabel,GUILayout.Height(20));
                    EditorGUILayout.BeginHorizontal();
                    GUI.DrawTexture(GUILayoutUtility.GetRect(154,132,GUILayout.Width(154)),thumbnail,ScaleMode.ScaleToFit);
                    EditorGUILayout.BeginVertical();
                    GUILayout.Label((info.format??info.kind)+"   ·   "+(info.bytes/1048576f).ToString("F2")+" MiB");
                    if(info.rules>0)GUILayout.Label($"{info.files} WAV   ·   {info.rules} 条规则");
                    else if(selection==4)GUILayout.Label($"{info.channels} ch    {info.rate} Hz    {info.duration:F2} s");
                    else if(selection==1)GUILayout.Label($"动画   {info.animations}");
                    else{
                        GUILayout.Label($"网格   {info.meshes}    材质   {info.materials}");
                        GUILayout.Label($"三角面   {info.triangles}   ·   {info.complexity}");
                        if(selection==0)GUILayout.Label($"人形骨骼   {info.bones}    弹簧组   {info.springs}");
                    }
                    EditorGUILayout.EndVertical();EditorGUILayout.EndHorizontal();
                    EditorGUILayout.LabelField("02   扩展信息",EditorStyles.boldLabel);
                    form.id=EditorGUILayout.TextField("包 ID",form.id);
                    form.version=EditorGUILayout.TextField("版本",form.version);
                    if(selection==2)form.bone=Bones[EditorGUILayout.Popup("挂点",Array.IndexOf(Bones,form.bone),Bones)];
                    if(selection==4 && info.rules==0)form.@event=Events[EditorGUILayout.Popup("触发事件",Array.IndexOf(Events,form.@event),Events)];
                    form.author=EditorGUILayout.TextField("作者",form.author);
                    form.source=EditorGUILayout.TextField("来源",form.source);
                    form.license=EditorGUILayout.TextField("许可",form.license);
                    form.rights=EditorGUILayout.ToggleLeft("我有权将此文件打包导出",form.rights);
                    using(new EditorGUI.DisabledScope(!form.rights)){
                        if(GUILayout.Button("导出 .moepack",GUILayout.Height(32))){
                            var file=EditorUtility.SaveFilePanel("导出扩展包","","content","moepack");
                            if(file.Length>0)Submit(true,file);
                        }
                    }
                }
            }
            if(!string.IsNullOrEmpty(message))EditorGUILayout.HelpBox(message,severity);
            EditorGUILayout.EndScrollView();
        }
    }
}
