using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace MoeMate.Desktop
{
    public sealed partial class Companion
    {
        sealed class PolishInput : UnityHost.IDesktopInput
        {
            readonly UnityHost.IDesktopInput source;
            public PolishInput(UnityHost.IDesktopInput source)=>this.source=source;
            public Vector2 Cursor{get;set;}=new(-2,-2);
            public Vector2 Contact=>Cursor;
            public bool Dragging{get;set;}
            public bool Sitting{get;set;}
            public bool Holding{get;set;}
            public bool Blocked;
            public bool Paused=>Blocked || source.Paused;
            public bool BrowsingPanel=>Blocked || source.BrowsingPanel;
            public float Left=>source.Left;public float Right=>source.Right;
            public float DragX=>0;public float DragY=>0;public float IdleSeconds=>0;
        }
        IEnumerator PolishCheck(){
            // Explicitly invoked disposable Player scenario; production input is untouched.
            var prior=inputService;var input=new PolishInput(Input);inputService=input;
            try{
                while(busy || poolBusy || wearBusy)yield return null;
                Options.enableSleep=Options.enableLocomotion=Options.autonomous=Options.entrance=false;
                settings.feedback.theme=1;settings.feedback.trail=false;
                var info=slot.Current.Info;
                Debug.Log("PolishCapabilities "+info.Format+" "+info.Interactions+" hints="+info.Warnings.Count);
                IEnumerator Shot(string key){
                    host.RoleCapture=Path.Combine(Path.GetDirectoryName(file),"polish-"+key+".png");
                    yield return new WaitForEndOfFrame();
                    Debug.Log("PolishShot "+key+" hover="+(hover.Active??"none")+" contact="+touch+" emitted="+emitted);
                }
                void Require(bool condition,string message){if(!condition)throw new InvalidOperationException("Polish: "+message);}
                for(int i=0;i<Behavior.IdlePoseCount;i++){
                    yield return new WaitForSecondsRealtime(1.25f);
                    yield return Shot("idle-"+i);behavior.NextPose();
                }
                slot.Current.TryAnchor("head",out float x,out float y);input.Cursor=new(x,y);
                yield return new WaitForSecondsRealtime(1);
                Require(hover.Active==null,"hover must be opt-in");
                Handle("hover:head");
                yield return new WaitForSecondsRealtime(.35f);Require(hover.Active==null,"dwell delay");
                yield return new WaitForSecondsRealtime(.7f);Require(hover.Active=="head","head hover");
                yield return Shot("head");
                input.Blocked=true;yield return null;yield return null;
                Require(hover.Active==null,"menu interruption");input.Blocked=false;input.Cursor=new(-2,-2);
                yield return new WaitForSecondsRealtime(2.2f);
                if((info.Interactions&InteractionFeature.Hands)!=0){
                    Handle("hover:hands");slot.Current.TryAnchor("leftHand",out x,out y);input.Cursor=new(x,y);
                    yield return new WaitForSecondsRealtime(1.1f);Require(hover.Active=="left","hand hover");
                    input.Cursor+=new Vector2(.025f,.04f);
                    yield return new WaitForSecondsRealtime(.25f);Require(hover.Active=="left","hand reach hysteresis");yield return Shot("hand");
                    input.Dragging=true;yield return null;yield return null;
                    Require(hover.Active==null,"drag interruption");
                    yield return Shot("drag");input.Dragging=false;
                }
                input.Cursor=new(-2,-2);hover.Reset();
                if(slot.Current is IAvatarWardrobe){
                    ChangeLook("body:85");while(wearBusy)yield return null;
                    ChangeLook("head:115");while(wearBusy)yield return null;
                    ChangeLook("chibi");while(wearBusy)yield return null;
                    yield return new WaitForSecondsRealtime(.4f);yield return Shot("chibi");
                    ChangeLook("chibi");while(wearBusy)yield return null;
                    Require(Closet.current.body==85 && Closet.current.head==115,"restore custom proportions");
                    ChangeLook("undo");while(wearBusy)yield return null;
                    Require(Closet.current.body==30,"undo chibi exit");
                    ChangeLook("chibi");while(wearBusy)yield return null;
                    Require(Closet.current.body==85 && Closet.current.head==115,"restore custom proportions after undo");
                }
                yield return new WaitForSecondsRealtime(.2f);sparks.Clear();
                Trigger("dance");yield return new WaitForSecondsRealtime(.12f);yield return Shot("notes");
                yield return new WaitForSecondsRealtime(.2f);sparks.Clear();
                Trigger("hello");yield return new WaitForSecondsRealtime(.12f);yield return Shot("stars");
                Save();var saved=Settings.Parse(File.ReadAllText(file));
                Require((profile==null?saved.orbitPreferences:saved.Find(profile.id).preferences).hover.head,"saved hover preference");
                Require(!Window.Hidden && host.Coverage>50,"visible native silhouette");
                Debug.Log("PolishPassed "+info.Format+" native="+host.Ready+" coverage="+host.Coverage);
            }finally{inputService=prior;}
            Application.Quit();
        }
    }
}
