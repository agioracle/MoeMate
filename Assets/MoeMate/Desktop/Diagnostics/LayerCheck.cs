using System.Collections;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MoeMate.Desktop
{
    public sealed partial class Companion
    {
        IEnumerator TestLayers(bool restart)
        {
            var rig=(IAvatarWardrobe)slot.Current;
            string folder=Path.GetDirectoryName(file);
            IEnumerator Shot(string label,int count,int hidden=0){
                while(busy || wearBusy || buildingGroup || packRefreshPending)yield return null;
                yield return new WaitForSecondsRealtime(.28f);
                var stats=rig.Inspection();
                var ok=stats.Contains("layers="+count) && stats.Contains("hidden="+hidden+" ");
                host.RoleCapture=Path.Combine(folder,label+".png");
                yield return new WaitForEndOfFrame();
                Debug.Log("Layers "+label+" "+ok+" "+stats);
            }
            void Set(bool enabled){
                var store=new PackStore(PackRoot);
                var list=JObject.Parse(store.Request("{'op':'list'}"));
                store.Request(new JObject{["op"]=enabled?"enable":"disable",["id"]="qa.cape",["revision"]=list["revision"]}.ToString());
                PackCommand("reload");
            }
            int masked=rig.Parts.Length>1?1:0;
            while(wearBusy)yield return null;
            if(restart){
                yield return Shot("restored",2,masked);
                ChangeLook("piece:0");yield return Shot("removed",1);
                ChangeLook("undo");yield return Shot("undo",2,masked);
                if(settings.library.Count==3){
                    var owner=profile;
                    var store=new PackStore(PackRoot);
                    var list=JObject.Parse(store.Request("{'op':'list'}"));
                    store.Request(new JObject{["op"]="bind",["id"]="qa.cape",["value"]=owner.BindingKey,["revision"]=list["revision"]}.ToString());
                    PackCommand("reload");
                    while(packRefreshPending || wearBusy)yield return null;
                    foreach(var actor in settings.library)if(actor!=owner){
                        var outfit=actor.preferences.wardrobe.current;
                        outfit.AddPiece(owner.preferences.wardrobe.current.pieces[0].path);
                    }
                    IEnumerator Party(string label){
                        SetGroup(3);
                        while(buildingGroup)yield return null;
                        yield return new WaitForSecondsRealtime(.35f);
                        bool valid=guests.Count==2;
                        foreach(var actor in guests.Select(g=>g.Current).Append(slot.Current)){
                            int expected=actor.Info.Fingerprint==owner.id?2:0;
                            valid&=((IAvatarWardrobe)actor).Inspection().Contains("layers="+expected);
                        }
                        Debug.Log("Party "+label+" "+valid);
                        host.RoleCapture=Path.Combine(folder,label+".png");
                        yield return new WaitForEndOfFrame();
                    }
                    yield return Party("primary");
                    Load(settings.library[1].path);
                    while(busy || wearBusy)yield return null;
                    yield return Party("guest");
                }
                Application.Quit();yield break;
            }
            yield return Shot("initial",0);
            ChangeLook("layer:"+catalog.Single(p=>p.id=="qa.cape").Location(PackRoot));
            yield return Shot("worn",1);
            if(masked>0)ChangeLook("cover:0:0");
            yield return Shot("covered",1,masked);
            ChangeLook("group:0:1");while(wearBusy)yield return null;
            ChangeLook("layer:"+Path.Combine(folder,"second.glb"));
            // Two notifications before the same async Wear completes must converge on the last revision.
            Set(false);Set(true);
            yield return Shot("stack",2,masked);
            ChangeLook("group:1:1");yield return Shot("exclusive",1);
            ChangeLook("undo");yield return Shot("combine",2,masked);
            Set(false);yield return Shot("disabled",1);
            Set(true);yield return Shot("enabled",2,masked);
            ChangeLook("layer:"+Path.Combine(folder,"broken.glb"));
            yield return Shot("rejected",2,masked);
            if(Closet.current.pieces.Count!=2)Debug.LogError("Layer failure persisted");
            Save();Application.Quit();
        }
    }
}
