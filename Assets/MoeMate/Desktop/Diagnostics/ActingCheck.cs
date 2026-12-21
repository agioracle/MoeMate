using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace MoeMate.Desktop
{
    public sealed partial class Companion
    {
        // Only the isolated -desktopTrace actor runner sets these inputs.
        string act;
        float actStart;
        Vector2 grasp,extension;
        int contactFrames;
        float actElapsed=>Time.unscaledTime-actStart;
        bool actDown=>act=="hand" && actElapsed<1.7f;
        void ActingInput(ref AvatarFrame frame){
            if(act=="hand"){
                frame.ContactX=grasp.x;frame.ContactY=grasp.y;
                var goal=actElapsed<.8f?grasp+new Vector2(.04f,.12f):extension;
                frame.CursorX=goal.x;frame.CursorY=goal.y;
            }
            if(act=="speech"){
                frame.Speech=new SpeechPose{Smile=.8f,Nod=4,Tilt=-6};
                frame.Mouth=.4f+.3f*Mathf.Sin(actElapsed*17);
            }
        }
        IEnumerator ActingCheck(){
            foreach(var entry in settings.library.ToArray()){
                if(profile!=entry)Load(entry.path);
                while(busy || wearBusy || poolBusy)yield return null;
                if(profile!=entry)throw new InvalidDataException("Unloaded actor");
                string id=entry.id.Substring(0,10);
                Options.autonomous=false;Options.enableLocomotion=false;Options.entrance=false;
                Options.enableSleep=false;Options.minWalkCycle=Options.maxWalkCycle=370;
                contactFrames=0;
                yield return new WaitForSecondsRealtime(.4f);
                foreach(string action in new[]{"gaze","drag","seat","walk","sleep","hand","food","speech","mapping"}){
                    IEnumerator Snap(string phase){
                        string key=id+"-"+action+"-"+phase;
                        host.RoleCapture=Path.Combine(Path.GetDirectoryName(file),key+".png");
                        yield return new WaitForEndOfFrame();
                        if(!slot.Current.TryAnchor("head",out float x,out float y) || !float.IsFinite(x+y))
                            throw new InvalidDataException("Invalid head position");
                        var stats=(IAvatarContactStats)slot.Current;
                        Debug.Log($"Act {key} state={behavior.Current.State} head={x:F4},{y:F4} hand={stats.Touch} contact={stats.SupportLeg} prop={life.Item} mouth={((IAvatarMouthProbe)slot.Current).ShapeWeight():F3}");
                    }
                    yield return Snap("before");
                    act=action;actStart=Time.unscaledTime;
                    if(act=="walk")Handle(Input.Right>Input.Left?"walkRight":"walkLeft");
                    if(act=="sleep")Handle("sleep");
                    if(act=="food"){replay=0;Choose(Prop.Cake);}
                    if(act=="hand"){
                        slot.Current.TryAnchor("leftHand",out float x,out float y);grasp=new Vector2(x,y);
                        slot.Current.TryAnchor("LeftUpperArm",out float sx,out float sy);
                        // Extend along the resting arm to exercise the edge of the reachable disc.
                        extension=grasp+(grasp-new Vector2(sx,sy))*.015f;
                    }
                    if(act=="mapping"){
                        string channel=slot.Current.Info.Channels.First(c=>c.Kind==ChannelKind.Expression).Id;
                        EditRig("map:0:"+channel);
                        if(!Prefs.rig.face.ContainsKey("Happy"))throw new InvalidDataException("Missing response");
                    }
                    float peak=0,low=100;
                    float duration=act=="hand"?1.6f:act=="food"?1.32f:act=="sleep"?1.05f:.78f;
                    while(actElapsed<duration){
                        if(act=="hand" && (actElapsed>.5f && actElapsed<.8f || actElapsed>1.4f) && slot.Current.TryAnchor("LeftHand",out float hx,out float hy)){
                            var goal=actElapsed<.8f?grasp+new Vector2(.04f,.12f):extension;
                            var delta=new Vector2((hx-goal.x)*Screen.width,(hy-goal.y)*Screen.height);
                            string test=actElapsed<.8f?"Grip":"Extension";
                            Debug.Log($"{test} {id} seconds={actElapsed:F4} pixels={delta.magnitude:F3}");
                        }
                        if(act=="food")replay=actElapsed;
                        if(act=="speech" && actElapsed>.15f){
                            float shape=((IAvatarMouthProbe)slot.Current).ShapeWeight();
                            peak=Mathf.Max(peak,shape);low=Mathf.Min(low,shape);
                        }
                        yield return null;
                    }
                    if(action=="speech")Debug.Log($"MouthRange {id} low={low:F3} peak={peak:F3}");
                    yield return Snap("active");
                    act=null;
                    if(action=="food"){replay=-1;Choose(Prop.None);}
                    if(action=="mapping")EditRig("reset");
                    Handle("wake");
                    yield return null;
                    yield return Snap("interrupt");
                    yield return new WaitForSecondsRealtime(.78f);
                    yield return Snap("ready");
                    if(life.Busy || behavior.Current.State!=Activity.Idle)throw new InvalidDataException("Action did not release");
                }
                Debug.Log("Acted "+id+" handFrames="+contactFrames+" food="+life.Fullness);
            }
            Application.Quit();
        }
    }
}
