using System;
using System.Collections;
using System.Linq;
using System.Runtime.InteropServices;
using UnityEngine;

namespace MoeMate.Desktop
{
    public sealed partial class Companion
    {
        readonly float[] metrics=new float[10];
        Pulse pulse=new();
        readonly DanceClock dance=new();
        DanceSettings Dance=>settings.dance;
        int senseFlags,senseState,lastHits,retries;
        bool danceManual,dancePaused,wasDance;
        float devicePoll,recoverAt,nextLevel,maxPeak;
        string meter="Off";
        int previousSlot=-1;
        void Sense(int flags,bool force=false)
        {
            nextRule=0;matchingApp=Dance.allowedApps.Count==0;
            senseFlags=flags;senseState=flags==0?0:1;
            Array.Clear(metrics,0,metrics.Length);
            pulse=new Pulse();lastHits=0;nextLevel=0;
            maxPeak=0;
            Capture.Start(flags,force);
            if(trace)Debug.Log($"Sense flags={flags} retry={retries}");
        }
        void ReadSense()
        {
            if(!Window.NativeWindow || senseFlags==0)return;
            float t=Time.unscaledTime;
            bool check=t>=devicePoll;
            if(check)devicePoll=t+1;
            int state=Capture.Read(metrics,check,Dance.threshold);
            if(state!=senseState){
                senseState=state;
                recoverAt=t+2;
                if(trace)Debug.Log($"Sense state={state}");
            }
            if(state==-3 && retries<3){retries++;Sense(senseFlags,true);return;}
            if(state==-2 && retries<3 && t>=recoverAt){
                retries++;recoverAt=t+Math.Min(8,2*retries);Sense(senseFlags,true);return;
            }
            if(state==2 && metrics[3]>100)retries=0;
            double onset=-1;
            if((int)metrics[1]!=lastHits){lastHits=(int)metrics[1];onset=Time.realtimeSinceStartupAsDouble-metrics[2];}
            pulse.Update(Time.unscaledDeltaTime,state==2 && matchingApp?metrics[0]:0,Dance.threshold,Time.realtimeSinceStartupAsDouble,matchingApp?onset:-1);
            maxPeak=Math.Max(maxPeak,metrics[0]);
            if(t>=nextLevel){
                nextLevel=t+1;
                meter=WaitingApp?"Waiting for app":state==2 && (senseFlags&1)!=0 && metrics[3]==0?"Waiting for audio":state==2?$"{maxPeak:F3}   ·   {pulse.Bpm:F0} BPM":state==1?"Starting…":state==-1?"Access required":"Unavailable";
                if(trace)Debug.Log($"Sense state={state} packets={metrics[3]} hits={lastHits} bpm={pulse.Bpm:F1} active={pulse.Active} peak={maxPeak:F4} ambient={ambientReady} screen={metrics[9]}");
                maxPeak=0;
                Refresh();
            }
        }
        void UpdateDance(float dt,Motion motion,bool touching,bool pause,ref Reaction r)
        {
            bool interrupt=motion.State!=Activity.Idle || touching || life.Busy || busy || pools?.Previewing==true;
            bool requested=danceManual || Dance.CanAutoDance((senseFlags&1)!=0,senseState==2 && pulse.Active,matchingApp);
            if(startAt!=0 && (NowMs>=startAt || !Dance.sync || dancePeers==0)){
                startAt=0;nextSend=0;Refresh();
            }
            if(following)dance.Follow(remote,NowMs,interrupt);
            else
                dance.Tick(Dance,dt,requested && startAt==0,interrupt,pause || dancePaused,pulse.Bpm,metrics[2]);
            if(dance.Playing){behavior.Attend();temperament.Attention();life.Interrupt();}
            if(dance.Pose.blend>0){
                r.Delight=Math.Max(r.Delight,.4f*dance.Pose.blend);
                r.Scan=r.Stretch=r.Yawn=0;
            }
            if(wasDance!=dance.Playing || previousSlot!=dance.Pose.slot){
                if(!following && !wasDance && dance.Playing)Trigger("dance");
                wasDance=dance.Playing;previousSlot=dance.Pose.slot;
                if(trace)Debug.Log($"Dance active={wasDance} slot={previousSlot} manual={danceManual} bpm={pulse.Bpm:F1}");
                Refresh();
            }
        }
        void DanceCommand(string arg)
        {
            string[] p=arg.Split(':');int n=p.Length>1?int.Parse(p[1]):0;
            if(following && p[0]!="sync"){
                if(p[0]=="stop"){Dance.sync=false;Save();linkPoll=0;PollDanceLink();Refresh();}
                else Say("Controlled by main window","跟随主窗口 · 停止可退出同步",true);
                return;
            }
            bool wasManual=danceManual;
            switch(p[0]){
                case "sync":Dance.sync=!Dance.sync;linkPoll=nextSend=0;break;
                case "seek":
                    if(pools?.UsingDance==true)pools.Seek(n/1000f);
                    else dance.Seek(n/1000f,Dance);
                    nextSend=0;return;
                case "listen":retries=0;Sense(senseFlags^1);break;
                case "retry":retries=0;Sense(senseFlags,true);break;
                case "manual":danceManual=!danceManual;dancePaused=false;break;
                case "pause":if(!dance.Playing && !danceManual)return;dancePaused=!dancePaused;break;
                case "stop":danceManual=dancePaused=false;Sense(senseFlags&~1);break;
                case "cycle":Dance.cycle=!Dance.cycle;break;
                case "queue":Dance.queue=!Dance.queue;pools?.SkipDance();break;
                case "pin":if(n>=0)Dance.queue=false;Dance.pin=n;if(n>=0){dance.Select(n);danceManual=true;dancePaused=false;}break;
                case "clip":
                    if(pools?.ChooseDance(n)!=true)return;
                    Dance.queue=true;Dance.pin=-1;danceManual=true;dancePaused=false;break;
                case "previous":
                    if(!Dance.queue || pools?.PreviousDance()!=true) dance.Select((dance.Pose.slot+Dance.count-1)%Dance.count);
                    Dance.pin=-1;danceManual=true;dancePaused=false;break;
                case "next":pools?.SkipDance();Dance.pin=-1;dance.Select((dance.Pose.slot+1)%Dance.count);danceManual=true;dancePaused=false;break;
                case "threshold":Dance.threshold=n/1000f;break;
                case "interval":Dance.interval=n;break;
                case "transition":Dance.transition=n/10f;break;
                case "count":Dance.count=n;break;
            }
            if(!danceManual || !Dance.sync)startAt=0;
            else if(!wasManual && !dance.Playing && dancePeers>0 && windowSlot==0)
                startAt=NowMs+(long)(DanceSettings.LeadSeconds*1000);
            nextSend=0;
            if(danceManual && !dancePaused && behavior.Current.State==Activity.Sleep)behavior.Wake();
            Dance.Normalize();Save();Refresh();
        }
        AvatarHost partner;
        bool partnerVisible,joining;
        float maxDrift;
        int duetFrames;
        async void ChoosePartner(string id)
        {
            if(joining || busy)return;
            if(id.Length==0){partner.Clear();partnerVisible=false;return;}
            var source=settings.Find(id);
            if(source==null || source==profile)return;
            joining=true;
            try{
                var model=await CurrentModel(source.path);
                if(!this || busy || !await partner.SwitchAsync(model) || !this)return;
                partner.Current.SetVisible(false);partnerVisible=false;
                pools?.Bind(partner.Current);
                pools?.RestartDance();
                status="Partner · "+source.name;
                if(trace)Debug.Log("Partner ready "+partner.Current.Info.Format);
            }
            catch(Exception ex){status="Partner unavailable · "+ex.Message;Debug.LogWarning(status);}
            finally{joining=false;if(this)Refresh();}
        }
        IEnumerator TestDuet()
        {
            var other=settings.library.First(x=>x!=profile);
            ChoosePartner(other.id);
            while(joining)yield return null;
            if(Argument("-danceFolder") is string folder){
                Handle("danceFolder:"+folder);while(poolBusy)yield return null;
            }
            Dance.queue=true;Handle("dance:manual");
            yield return new WaitForSecondsRealtime(4);
            Handle("dance:pause");float frozen=pools?.ClipTime??-1;
            yield return new WaitForSecondsRealtime(1);
            Debug.Log($"Queue paused={frozen==pools?.ClipTime} at={frozen:F2}");
            Handle("dance:pause");Handle("dance:next");
            yield return new WaitForSecondsRealtime(4);
            Handle("sleep");yield return new WaitForSecondsRealtime(1);Handle("wake");
            yield return new WaitForSecondsRealtime(3);
            Debug.Log($"Duet frames={duetFrames} maxDrift={maxDrift:F5}");
            Handle("dance:stop");ChoosePartner("");
        }
        IEnumerator TestDance(string mode)
        {
            if(mode=="tint"){
                Sense(6);
                yield return new WaitForSecondsRealtime(1.5f);
                Debug.Log($"Card blue={ambientReady && environment.b>environment.r} ambient={ambientReady}");
                yield return new WaitForSecondsRealtime(3);
                Debug.Log($"Card red={ambientReady && environment.r>environment.b} ambient={ambientReady}");
                Sense(0);
                yield break;
            }
            if(mode=="audio" || mode=="ambient"){
                Handle(mode=="audio"?"dance:listen":"light:ambient");
                yield return new WaitForSecondsRealtime(90);
                Sense(0);
                yield break;
            }
            Handle("dance:count:24");Handle("dance:transition:3");
            for(int i=0;i<24;i++){
                Handle("dance:pin:"+i);
                yield return new WaitForSecondsRealtime(.95f);
                Debug.Log($"Slot {dance.Pose.slot} blend={dance.Pose.blend:F2} coverage={host.Coverage}");
            }
            Handle("dance:pause");float phase=dance.Pose.phase;
            yield return new WaitForSecondsRealtime(1);
            Debug.Log($"Dance paused={dance.Pose.phase==phase}");
            Handle("dance:pause");Handle("sleep");
            yield return new WaitForSecondsRealtime(1);Handle("wake");
            yield return new WaitForSecondsRealtime(1);Handle("dance:stop");
        }
    }
}
