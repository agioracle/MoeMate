using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using MoeMate.Vrm;
using Newtonsoft.Json;
using UnityEngine;

namespace MoeMate.Desktop
{
    public sealed partial class Companion
    {
        [DllImport("MoeDesktop")] static extern IntPtr MMDancePoll(out int peers);
        [DllImport("MoeDesktop")] static extern void MMDancePost(string message);
        static long NowMs=>DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        int dancePeers;
        double linkPoll,nextSend,nextRule;
        long startAt,publishSequence;
        DanceSnapshot lastAccepted;
        bool following,matchingApp=true;
        bool WaitingApp=>(senseFlags&1)!=0 && !matchingApp;
        DanceSnapshot remote;
        string requestedHash,remoteTitle;
        VrmaClip linkedClip,boundClip;
        IAvatarSession boundOwner,boundPartner;
        PoolPlayer boundPool;
        bool linkedPlayback;
        float linkedTime;
        bool LinkedClip=>linkedPlayback && boundClip!=null;
        bool Frozen=>following?remote.paused:dancePaused;

        void PollDanceLink()
        {
            double time=Time.realtimeSinceStartupAsDouble;
            if((senseFlags&1)!=0 && time>=nextRule){
                nextRule=time+.5;
                bool match=Dance.allowedApps.Count==0 || Capture.AudioAllowed;
                if(match!=matchingApp){
                    matchingApp=match;pulse=new Pulse();maxPeak=0;
                    if(trace)Debug.Log($"Audio rule allowed={match}");
                    Refresh();
                }
            }
            if(!Panels.Ready || time<linkPoll)return;
            linkPoll=time+(following && remote?.playing==true?0:DanceSettings.PollSeconds);
            var ptr=MMDancePoll(out dancePeers);
            long now=NowMs;
            if(windowSlot==0)return;
            if(ptr!=IntPtr.Zero && Dance.sync){
                try{
                    var state=JsonConvert.DeserializeObject<DanceSnapshot>(Marshal.PtrToStringUTF8(ptr));
                    if(state!=null && state.AcceptAfter(lastAccepted,now))remote=lastAccepted=state;
                }catch(JsonException){/* Expire the last valid sample even during malformed traffic. */}
            }
            bool active=Dance.sync && remote!=null && remote.linked && remote.Fresh(now);
            if(!active)remote=null;
            if(active!=following){
                following=active;danceManual=dancePaused=false;startAt=0;
                if(active && (senseFlags&1)!=0)Sense(senseFlags&~1);
                if(trace)Debug.Log($"Dance link following={active} capture={senseFlags&1}");
                Refresh();
            }
            string hash=remote?.hash;
            if(hash!=requestedHash){
                requestedHash=hash;linkedClip=null;remoteTitle=null;
                if(hash!=null)ReadLinkedClip(remote.path,hash);
                Refresh();
            }
            if(following && (remote.playing || remote.startAt!=0) && behavior.Current.State==Activity.Sleep)behavior.Wake();
        }

        // Read-only, transient binding. Never add the parent's files to the child's library.
        async void ReadLinkedClip(string path,string fingerprint)
        {
            try{
                if(!Path.IsPathRooted(path) || !string.Equals(Path.GetExtension(path),".vrma",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException();
                var clip=await Task.Run(()=>VrmaClip.Read(path));
                if(!this || requestedHash!=fingerprint)return;
                if(clip.Fingerprint!=fingerprint)throw new InvalidDataException();
                if(trace)Debug.Log($"Linked clip ready {NowMs} planned={remote?.startAt}");
                linkedClip=clip;remoteTitle=Path.GetFileNameWithoutExtension(path);Refresh();
            }catch(Exception){
                if(this && requestedHash==fingerprint){if(trace)Debug.Log("Linked clip unavailable");remoteTitle=Tr("Dance fallback");Refresh();}
            }
        }
        void PublishDance(bool paused)
        {
            if(windowSlot!=0 || dancePeers==0 || Time.realtimeSinceStartupAsDouble<nextSend)return;
            bool playing=Dance.sync && dance.Playing;
            nextSend=Time.realtimeSinceStartupAsDouble+(playing?DanceSettings.PollSeconds:.25);
            bool clip=playing && pools?.UsingDance==true;
            var state=new DanceSnapshot{
                sequence=++publishSequence,stamp=NowMs,startAt=startAt,linked=Dance.sync,playing=playing,paused=playing && paused,
                pose=dance.Pose,elapsed=dance.Elapsed,beats=pulse.Bpm>0?pulse.Bpm/60:1.75f,
                position=clip?pools.ClipTime:0,rate=clip?pools.Rate:1,
                duration=clip?pools.DanceDuration:Dance.interval,layer=clip?pools.Layer:MotionLayer.Full,
                path=clip?pools.DancePath:null,hash=clip?pools.DanceHash:null
            };
            if(startAt!=0 && !playing && Dance.queue)pools?.PrepareDance(state);
            MMDancePost(JsonConvert.SerializeObject(state));
        }
        void BindLinkedDance(IAvatarSession pair)
        {
            bool active=following && dance.Playing;
            if(active){
                linkedTime=remote.ClipAt(remote.Age(NowMs));
                if(!linkedPlayback || linkedClip!=boundClip || boundOwner!=slot.Current || boundPool!=pools || boundPartner!=pair){
                    linkedPlayback=true;boundOwner=slot.Current;boundPartner=pair;boundClip=linkedClip;boundPool=pools;
                    void Bind(IAvatarSession session){
                        if(!(session is IAvatarMotionBank bank))return;
                        if(boundClip==null){session.Stop(.12f);return;}
                        bank.Bind(Activity.Dance,new List<VrmaClip>{boundClip});
                        session.Play("Dance",0,true,.12f);
                    }
                    Bind(slot.Current);Bind(pair);
                }
            }else if(linkedPlayback){
                linkedPlayback=false;boundClip=null;boundOwner=boundPartner=null;boundPool=null;
                pools?.RestartDance();
                slot.Current.Stop(.12f);pair?.Stop(.12f);
                pools?.Bind(slot.Current);
                if(pair!=null)pools?.Bind(pair);
            }
        }
        double nextSample;
        bool observedPause;
        float observedPosition;
        void TraceLink(in AvatarFrame frame)
        {
            if(!trace || (windowSlot==0 && dancePeers==0))return;
            if(Frozen && frame.DanceClip && slot.Current is IAvatarDanceTime sampled){
                if(!observedPause || Mathf.Abs(observedPosition-sampled.Time)>.0001f)
                    Debug.Log(FormattableString.Invariant($"LinkPausedFrame {NowMs} {windowSlot} {sampled.Time:F4}"));
                observedPause=true;observedPosition=sampled.Time;
            }else observedPause=false;
            if(Time.realtimeSinceStartupAsDouble<nextSample)return;
            nextSample=Time.realtimeSinceStartupAsDouble+.12;
            float pos=frame.DanceClip && slot.Current is IAvatarDanceTime rig?rig.Time:frame.Dance.phase;
            Debug.Log(FormattableString.Invariant($"LinkSample {NowMs} {windowSlot} {following} {dance.Playing} {Frozen} {frame.Dance.slot} {frame.DanceClip} {pos:F4} {senseFlags&1} {(following?boundClip?.Fingerprint:pools?.DanceHash)??"-"}"));
        }
    }
}
