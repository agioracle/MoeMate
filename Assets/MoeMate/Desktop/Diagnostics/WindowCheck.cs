using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MoeMate.Desktop
{
    public sealed partial class Companion
    {
        bool blankCandidate;
        IEnumerator VerifyRollback()
        {
            while(busy || wearBusy)yield return null;
            var original=slot.Current;
            var id=settings.selected;
            var next=settings.library.First(x=>x.id!=id);
            Handle("wear:chibi");
            while(wearBusy)yield return null;
            var undo=undoLook;
            Handle("group:3");
            while(buildingGroup)yield return null;
            var trio=guests.Select(x=>x.Current).ToArray();
            Handle("chat");
            ThreadLog.Lines.Add("P9");
            draft="draft";lastSpeech="previous";
            Panel(false);
            Choose(Prop.Cake);
            var held=life;
            var before=revision;
            string bad=Path.Combine(Path.GetDirectoryName(file),"invalid.vrm");
            File.WriteAllText(bad,"bad");
            bool Same()=>original==slot.Current && id==settings.selected && revision==before &&
                groupSize==3 && trio.Length==2 && guests.Select(x=>x.Current).SequenceEqual(trio) &&
                held==life && life.Item==Prop.Cake && undo!=null && undoLook==undo &&
                draft=="draft" && lastSpeech=="previous" && ThreadLog.Lines.Last()=="P9" &&
                Settings.Parse(File.ReadAllText(file)).selected==id;
            Window.Command(17);Debug.Log("RollbackShot before "+Same());
            yield return new WaitForSecondsRealtime(1.5f);
            Load(bad);
            while(busy)yield return null;
            Window.Command(17);Debug.Log("RollbackShot invalid "+Same());
            yield return new WaitForSecondsRealtime(1.5f);
            Handle("locate:"+id+":"+next.path);
            while(busy)yield return null;
            Window.Command(17);Debug.Log("RollbackShot mismatch "+Same());
            yield return new WaitForSecondsRealtime(1.5f);
            Load(next.path);Handle("cancel");
            while(busy)yield return null;
            Window.Command(17);Debug.Log("RollbackShot cancel "+Same());
            yield return new WaitForSecondsRealtime(1.5f);
            Handle("replace:"+id+":"+next.path);
            while(busy)yield return null;
            Window.Command(17);Debug.Log("RollbackShot duplicate "+Same());
            yield return new WaitForSecondsRealtime(1.5f);
            blankCandidate=true;
            try{
                Load(next.path);
                while(busy)yield return null;
            }finally{blankCandidate=false;}
            Window.Command(17);Debug.Log("RollbackShot blank "+(Same() && status.Contains("Empty first frame")));
            yield return new WaitForSecondsRealtime(1.5f);
            string actual=file;
            try{
                file=Path.Combine(bad,"desktop.json");
                Load(next.path);
                while(busy)yield return null;
            }finally{file=actual;}
            Window.Command(17);Debug.Log("RollbackShot storage "+Same());
            yield return new WaitForSecondsRealtime(1.5f);
            var relocated=Path.Combine(Path.GetDirectoryName(file),"moved.vrm");
            File.Copy(next.path,relocated);
            next.path=relocated+".missing";
            Handle("locate:"+next.id+":"+relocated);
            while(busy)yield return null;
            Window.Command(17);Debug.Log("RollbackShot success "+(revision==before+1 && settings.selected==next.id && profile==next && profile.path==relocated && groupSize==1 && !life.Busy && draft=="" && undoLook==null));
            yield return new WaitForSecondsRealtime(1.5f);
            Handle("size:75");
            var prior=next.id;
            string identity=next.BindingKey;
            Handle("replace:"+prior+":"+Argument("-updateModel"));
            while(busy)yield return null;
            Window.Command(17);Debug.Log("RollbackShot updated "+(profile==next && next.id!=prior && settings.library.Count==3 &&
                Mathf.Approximately(profile.zoom,.75f) && Settings.Parse(File.ReadAllText(file)).selected==next.id &&
                profile.BindingKey==identity && Settings.Parse(File.ReadAllText(file)).Find(next.id).BindingKey==identity));
            yield return new WaitForSecondsRealtime(2);
            Application.Quit();
        }
    }
}
