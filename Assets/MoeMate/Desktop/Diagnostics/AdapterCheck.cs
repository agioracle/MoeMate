using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
namespace MoeMate.Desktop {
    public sealed partial class Companion {
        IEnumerator TestAdapters(){
            Debug.Log("Adapters "+string.Join(",",UnityHost.AvatarFactory.Available));
            var entries=settings.library.ToArray();
            foreach(var entry in entries){
                if(profile!=entry)Load(entry.path);
                while(busy || wearBusy || poolBusy)yield return null;
                if(profile!=entry)throw new InvalidOperationException("Adapter failed "+entry.path);
                Options.autonomous=Options.enableLocomotion=Options.enableSleep=false;
                yield return new WaitForSecondsRealtime(.6f);
                var key=entry.name;
                if(host.Coverage<400)throw new InvalidOperationException("No visible pixels "+key);
                host.RoleCapture=Path.Combine(Path.GetDirectoryName(file),key+".png");
                yield return new WaitForEndOfFrame();
                Debug.Log("AdapterVerified "+key+" format="+slot.Current.Info.Format+" pixels="+host.Coverage+" humanoid="+slot.Supports(Feature.Humanoid));
            }
            var previous=slot.Current;string selected=settings.selected;
            var broken=Path.Combine(Path.GetDirectoryName(file),"broken.moe2d");
            File.WriteAllText(broken,"invalid");Load(broken);
            while(busy)yield return null;
            yield return new WaitForSecondsRealtime(.3f);
            bool rolled=slot.Current==previous && settings.selected==selected && Settings.Parse(File.ReadAllText(file)).selected==selected;
            if(!rolled)throw new InvalidOperationException("Adapter rollback failed");
            Debug.Log("AdapterRollback True");
            var cubism=Path.Combine(Path.GetDirectoryName(file),"missing.model3.json");
            File.WriteAllText(cubism,"{}");Load(cubism);
            while(busy)yield return null;
            bool fallback=slot.Current==previous && settings.selected==selected && !UnityHost.AvatarFactory.IsAvailable("model3");
            if(!fallback)throw new InvalidOperationException("Missing backend did not preserve session");
            Debug.Log("CubismFallback True");
            Load(entries.Single(e=>e.path.EndsWith(".moe2d")).path);
            while(busy || wearBusy || poolBusy)yield return null;
            SetGroup(3);while(buildingGroup)yield return null;
            if(groupSize!=3)throw new InvalidOperationException("Mixed group failed");
            yield return new WaitForSecondsRealtime(.5f);
            host.RoleCapture=Path.Combine(Path.GetDirectoryName(file),"mixed.png");
            yield return new WaitForEndOfFrame();
            Debug.Log("AdapterMixed True");
            Application.Quit();
        }
    }
}
