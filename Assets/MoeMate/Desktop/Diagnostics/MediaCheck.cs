using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
namespace MoeMate.Desktop {
    public sealed partial class Companion {
        IEnumerator TestMedia(){
            var folder=Argument("-mediaFolder");
            foreach(var entry in settings.library.ToArray()){
                if(profile!=entry)Load(entry.path);
                while(busy || poolBusy || wearBusy)yield return null;
                Options.autonomous=Options.enableLocomotion=Options.enableSleep=false;
                foreach(var path in Directory.GetFiles(folder).Where(MediaFiles.Supported).OrderBy(p=>p)){
                    ChangeMedia("0:"+Path.GetFullPath(path));
                    DanceCommand("clip:0");
                    float end=Time.unscaledTime+35;
                    while((!mediaSource || !mediaSource.isPlaying) && Time.unscaledTime<end)yield return null;
                    if(!mediaSource || !mediaSource.isPlaying)throw new InvalidOperationException("Media not playing "+path+" "+status);
                    yield return new WaitForSecondsRealtime(.3f);
                    float before=mediaSource.time;
                    if(before<=0)throw new InvalidOperationException("Media clock did not advance");
                    DanceCommand("pause");yield return new WaitForSecondsRealtime(.2f);
                    float at=mediaSource.time;yield return new WaitForSecondsRealtime(.2f);
                    if(mediaSource.isPlaying || Mathf.Abs(mediaSource.time-at)>.03f)throw new InvalidOperationException("Pause failed");
                    DanceCommand("seek:700");yield return new WaitForSecondsRealtime(.2f);
                    float expected=pools.ClipTime%mediaSource.clip.length;
                    if(Mathf.Abs(mediaSource.time-expected)>.12f)throw new InvalidOperationException("Seek failed "+mediaSource.time+" / "+expected);
                    DanceCommand("pause");yield return new WaitForSecondsRealtime(.2f);
                    if(!mediaSource.isPlaying)throw new InvalidOperationException("Resume failed");
                    Studio(false);
                    string key=entry.id.Substring(0,10)+"-"+Path.GetExtension(path).Substring(1);
                    host.RoleCapture=Path.Combine(Path.GetDirectoryName(file),key+".png");
                    yield return new WaitForEndOfFrame();
                    Debug.Log("MediaVerified "+key+" duration="+mediaSource.clip.length+" position="+mediaSource.time);
                    DanceCommand("stop");yield return null;
                }
                ChangeMedia("0:");
                if(CurrentPools.items[0].media!=null)throw new InvalidOperationException("Clear failed");
            }
            Save();Application.Quit();
        }
    }
}
