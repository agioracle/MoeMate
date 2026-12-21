using System;using System.Collections;using System.IO;using System.Linq;using UnityEngine;
namespace MoeMate.Desktop {public sealed partial class Companion {
    IEnumerator TestModules(){
        Debug.Log("ModuleAdapters "+string.Join(",",UnityHost.AvatarFactory.Available));
        foreach(var entry in settings.library.ToArray()){
            bool supported=UnityHost.AvatarFactory.CanLoad(entry.path,GetComponent<Camera>());
            var previous=slot.Current;string old=settings.selected;
            Load(entry.path);while(busy || wearBusy || poolBusy)yield return null;
            yield return new WaitForSecondsRealtime(.5f);
            bool valid=supported?profile==entry:slot.Current==previous && settings.selected==old;
            if(!valid || host.Coverage<400)throw new InvalidOperationException("Module switch failed");
            string key=entry.id.Substring(0,10);
            host.RoleCapture=Path.Combine(Path.GetDirectoryName(file),key+".png");yield return new WaitForEndOfFrame();
            Debug.Log("ModuleVerified "+key+" supported="+supported+" visible="+host.Coverage);
        }
        SetGroup(3);while(buildingGroup)yield return null;
        if(groupSize!=3)throw new InvalidOperationException("Module group failed");
        host.RoleCapture=Path.Combine(Path.GetDirectoryName(file),"group.png");yield return new WaitForEndOfFrame();
        Debug.Log("ModuleGroup True");Application.Quit();
    }
}}
