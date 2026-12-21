using System;
using System.Collections;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace MoeMate.Desktop
{
    public sealed partial class Companion
    {
        string reviewTicket,reviewHash,reviewPath;
        int reviewGeneration;
        Profile reviewTarget;
        async void InspectModel(string path,Profile target){
            if(busy || storage.ReadOnly)return;
            if(path.EndsWith(".moe2d",StringComparison.OrdinalIgnoreCase) || path.EndsWith(".model3.json",StringComparison.OrdinalIgnoreCase)){Load(path);return;}
            string token=reviewTicket=Guid.NewGuid().ToString("N");
            int generation=loadTicket;
            try{
                var m=await System.Threading.Tasks.Task.Run(()=>UnityHost.AvatarFactory.Inspect(path));
                if(!this || generation!=loadTicket || token!=reviewTicket || !Content.Ready)return;
                reviewPath=path;reviewHash=m.info.Fingerprint;reviewTarget=target;reviewGeneration=generation;
                string Text(string s){
                    if(string.IsNullOrWhiteSpace(s))return "—";
                    return s.Substring(0,Math.Min(256,s.Length)).Replace('\n',' ').Replace('\r',' ');
                }
                string name=Text(m.info.Name);
                if(target!=null)name=Text(target.name)+" → "+name;
                Content.Review(JsonConvert.SerializeObject(new{
                    ticket=token,name,replace=target!=null,format=m.info.Format,m.bytes,m.meshes,
                    bones=m.bones.ToString(),expressions=m.expressions.ToString(),hash=reviewHash,
                    author=Text(m.info.Author),license=Text(m.info.License)
                }));
                if(trace)Debug.Log("ModelReview "+token+" "+reviewHash.Substring(0,10));
            }catch(Exception error){
                if(!this || token!=reviewTicket)return;
                reviewTicket=null;status="Import failed · "+error.Message;
                if(Content.Ready){Notifications.Notice(Tr("Switch failed"),false);visibleFor=4;}
                Refresh();
            }
        }
        void ApproveModel(string token){
            if(busy || reviewTicket!=token || reviewGeneration!=loadTicket || (reviewTarget!=null && reviewTarget!=profile))return;
            reviewTicket=null;
            Load(reviewPath,expected:reviewHash,replace:reviewTarget);
        }
        void LowMemory(){
            if(!this || !ready || slot?.Current==null)return;
            slot.Cancel();reviewTicket=null;
            if(!TrySave())return;
            ClearGroup();
            partner.Clear();partnerVisible=false;
            DisposePortrait();
            Resources.UnloadUnusedAssets();
            status="Low memory · solo";Refresh();
        }
        IEnumerator TestReview(){
            var models=settings.library.ToArray();
            foreach(var entry in models){
                int old=revision;
                Handle("inspectModel:"+entry.path);
                while(revision==old || busy || wearBusy)yield return null;
                yield return new WaitForSecondsRealtime(.35f);
                host.RoleCapture=Path.Combine(Path.GetDirectoryName(file),entry.id.Substring(0,10)+".png");
                yield return new WaitForEndOfFrame();
                Debug.Log("Approved "+profile.id.Substring(0,10));
            }
            SetGroup(3);
            while(buildingGroup)yield return null;
            int count=guests.Count;
            var current=slot.Current;
            LowMemory();
            yield return new WaitForSecondsRealtime(.6f);
            Debug.Log("MemoryRecovery "+(count==2 && guests.Count==0 && slot.Current==current &&
                Settings.Parse(File.ReadAllText(file)).selected==profile.id));
            Application.Quit();
        }
    }
}
