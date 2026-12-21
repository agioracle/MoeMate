using System.Collections;
using System.IO;
using UnityEngine;

namespace MoeMate.Desktop
{
    public sealed partial class Companion
    {
        IEnumerator TestWardrobe()
        {
            string root=Argument("-samples");
            string ring=Path.Combine(root,"Props/BerryRing.glb");
            string cape=Path.Combine(root,"Clothing/Capelet.glb");
            var rig=(IAvatarWardrobe)slot.Current;
            IEnumerator Step(string command,string label,float pause=.16f)
            {
                ChangeLook(command);
                while(wearBusy)yield return null;
                yield return new WaitForSecondsRealtime(pause);
                Debug.Log($"P7 {label} {rig.Inspection()} status={status}");
            }
            while(wearBusy)yield return null;
            Debug.Log("P7 initial "+rig.Inspection());
            Debug.Log($"P7 start parts={rig.Parts.Length} mats={rig.Materials.Length} anchors={rig.Bones.Length} packs={catalog.Count}");
            yield return Step("reset","reset");
            yield return Step("add:Head:"+ring,"head");
            yield return Step("add:RightHand:"+ring,"hand");
            yield return Step("y:RightHand:-5","offset");
            yield return Step("pitch:RightHand:45","angle");
            yield return Step("toggle:RightHand","off");
            yield return Step("toggle:RightHand","on");
            yield return Step("garment:"+cape,"cloth",1);
            yield return Step("fabric:3","fabric");
            yield return Step("tint:0:1","rose");
            yield return Step("tint:0:0","untint");
            if(rig.Parts.Length>1){
                yield return Step("mesh:0","hidden");
                yield return Step("mesh:0","visible");
            }
            yield return Step("save:7","save");
            yield return Step("move:Head:RightHand","conflict");
            yield return Step("undo","undo");
            yield return Step("garment:"+ring,"invalid");
            if(Argument("-badJoint")!=null)yield return Step("garment:"+Argument("-badJoint"),"badJoint");
            yield return Step("chibi","chibi",1);
            yield return Step("use:7","restore");
            yield return Step("reset","clean");
            if(catalog.Count>0){
                PackCommand(catalog[0].id);
                yield return new WaitForSecondsRealtime(1);
                Debug.Log("P7 pack "+rig.Inspection());
            }
            yield return Step("use:7","finish");
            if(Argument("-switchWardrobe")!=null && settings.library.Count>=2){
                string path=profile.path;
                Load(settings.library.Find(p=>p!=profile).path);
                while(busy || wearBusy)yield return null;
                Debug.Log("P7 switched "+((IAvatarWardrobe)slot.Current).Inspection());
                Load(path);
                while(busy || wearBusy)yield return null;
                Debug.Log("P7 returned "+((IAvatarWardrobe)slot.Current).Inspection());
            }
        }
    }
}
