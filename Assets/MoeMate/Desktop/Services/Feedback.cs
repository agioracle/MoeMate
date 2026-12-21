using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using Random=UnityEngine.Random;

namespace MoeMate.Desktop
{
    public sealed partial class Companion
    {
        FeedbackOptions FX=>settings.feedback;
        Dictionary<string,AudioClip> voices=new();
        AudioSource speech,impact,menuClick;
        AudioClip rustle,click;
        ParticleSystem sparks;
        Material glint;
        int voiceTicket,voiceCount,emitted;
        float voiceAfter,fxAfter,menuAfter,trailAfter;
        Vector2 oldPointer;
        float contactFxAfter;
        static AudioClip MakeClip(string key,VoiceSample data)
        {
            var clip=AudioClip.Create(key,data.Samples.Length/data.Channels,data.Channels,data.Rate,false);
            clip.SetData(data.Samples,0);
            return clip;
        }
        static AudioClip Noise(string key,int length)
        {
            var noise=new System.Random(37);
            var samples=new float[length];
            float v=0;
            for(int i=0;i<length;i++){
                v=v*.65f+((float)noise.NextDouble()-.5f)*.18f;
                samples[i]=v*MathF.Pow(1-(float)i/length,2);
            }
            return MakeClip(key,new VoiceSample{Samples=samples,Channels=1,Rate=24000});
        }
        void StartFeedback()
        {
            AudioSource Source(){
                var a=gameObject.AddComponent<AudioSource>();
                a.playOnAwake=false;a.spatialBlend=0;return a;
            }
            speech=Source();impact=Source();menuClick=Source();layer=Source();bubble=Source();typing=Source();
            click=Noise("Click",650);rustle=Noise("Rustle",3700);
            var go=new GameObject("Touch sparks");
            sparks=go.AddComponent<ParticleSystem>();
            sparks.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main=sparks.main;main.playOnAwake=false;main.maxParticles=96;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.useUnscaledTime=true;
            var emission=sparks.emission;emission.enabled=false;
            var shape=sparks.shape;shape.enabled=false;
            var curve=sparks.sizeOverLifetime;curve.enabled=true;
            curve.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.EaseInOut(0,1,1,0));
            glint=new Material(Resources.Load<Shader>("Spark"));
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial=glint;
            sparks.Play();
            ApplyVolumes();
        }
        void ApplyVolumes(){speech.volume=FX.voice;impact.volume=FX.effect;menuClick.volume=FX.menu;}
        void ClearVoices()
        {
            voiceTicket++;
            foreach(var source in new[]{speech,layer,bubble,typing,menuClick})if(source){source.Stop();source.clip=null;}
            sounds=new EventPicker(Environment.TickCount);cues.Clear();startupAt=-1;
            foreach(var clip in voices.Values)Destroy(clip);
            voices.Clear();voiceAfter=0;
        }
        void ReleaseFeedback()
        {
            ClearVoices();
            if(sparks)Destroy(sparks.gameObject);
            if(glint)Destroy(glint);
            if(rustle)Destroy(rustle);
            if(click)Destroy(click);
        }
        async Task LoadVoices(string directory)
        {
            if(busy || string.IsNullOrWhiteSpace(directory) || !Available(directory,"voice"))return;
            int ticket=++voiceTicket;
            var next=new Dictionary<string,AudioClip>();
            try{
                var scope=bindings;
                string identity=profile?.BindingKey;
                var read=Task.Run(()=>VoiceLibrary.Read(scope==null?directory:scope.Resolve(directory,"voice",identity)
                    ??throw new InvalidDataException("Voice pack disabled")));
                if(await Task.WhenAny(read,Task.Delay(8000))!=read){
                    _=read.ContinueWith(t=>{_ = t.Exception;},TaskContinuationOptions.OnlyOnFaulted);
                    throw new TimeoutException("Voice folder unavailable");
                }
                var data=await read;
                if(!this || ticket!=voiceTicket)return;
                foreach(var pair in data.Samples)next.Add(pair.Key,MakeClip(pair.Key,pair.Value));
                ClearVoices();voices=next;Prefs.voicePath=directory;cues=data.Rules;
                startupAt=Time.unscaledTime+3;
                status=$"Voices · {voices.Count}";Save();Refresh();
                if(trace)Debug.Log($"Voices loaded={voices.Count}");
                Trigger("hello");
            }catch(Exception e){
                if(next!=voices)foreach(var clip in next.Values)Destroy(clip);
                if(!this || ticket!=voiceTicket)return;
                status="Voice pack · "+e.Message;Debug.LogWarning(status);Refresh();
            }
        }
        void FeedbackCommand(string arg)
        {
            var p=arg.Split(':');
            float level=p.Length>1?int.Parse(p[1])/100f:0;
            switch(p[0]){
                case "unload":resumeVoice=false;ClearVoices();Prefs.voicePath=null;Prefs.restoreVoice=false;break;
                case "restore":Prefs.restoreVoice=!Prefs.restoreVoice;break;
                case "reload":_=LoadVoices(Prefs.voicePath);return;
                case "test":
                    if(cues.Count>0)CharacterVoice(cues.Exists(c=>c.trigger=="hello")?"hello":cues[0].trigger);
                    return;
                case "voice":FX.voice=level;break;
                case "effect":FX.effect=level;break;
                case "menu":FX.menu=level;break;
                case "sound":FX.effects=!FX.effects;break;
                case "trail":FX.trail=!FX.trail;break;
                case "theme":FX.theme=int.Parse(p[1]);sparks.Clear();break;
            }
            FX.Normalize();ApplyVolumes();Save();Refresh();
        }
        void ClickSound()=>MenuCue("menuButton");
        void CharacterVoice(string key)
        {
            if(ringing!=Notice.None || Window.Hidden || Time.unscaledTime<voiceAfter || (reader.isPlaying || Speaking) || speech.isPlaying)return;
            bool main=Cue(key,speech,FX.voice);
            bool extra=Cue(key,layer,FX.voice,true);
            if(main || extra){
                voiceAfter=Time.unscaledTime+.5f;voiceCount++;
                if(trace)Debug.Log($"Voice event={key} samples={(main?speech:layer).clip.samples}");
            }
        }
        void Trigger(string key)
        {
            if(Window.Hidden)return;
            DispatchEvent(key);CharacterVoice(key);
            float now=Time.unscaledTime;
            if(now<fxAfter)return;
            fxAfter=now+.16f;
            if(FX.effects){
                impact.clip=rustle;impact.pitch=key=="drag"?Random.Range(.9f,1.1f):1;
                impact.Play();
            }
            var at=Input.Cursor;
            string anchor=key=="left"?"leftHand":key=="right"?"rightHand":"head";
            if(slot?.Current!=null && slot.Current.TryAnchor(anchor,out float x,out float y))at=new Vector2(x,y);
            Emit(at,14,key=="head" || key=="food"?2:key=="dance"?3:1);
            contactFxAfter=now+.85f;
        }
        void SustainFeedback(string region){
            if(region!="head" || Time.unscaledTime<contactFxAfter)return;
            contactFxAfter=Time.unscaledTime+.85f;
            if(slot.Current.TryAnchor("head",out float x,out float y))Emit(new Vector2(x,y),4,2);
        }
        void Emit(Vector2 at,int count,int shape=1)
        {
            if(FX.theme==0)return;
            var pos=GetComponent<Camera>().ViewportToWorldPoint(new Vector3(Mathf.Clamp(at.x,.1f,.9f),Mathf.Clamp(at.y,.1f,.9f),.8f));
            for(int i=0;i<count;i++){
                Color c=FX.theme==1?new Color(1,.43f,.64f):FX.theme==2?new Color(.19f,.95f,1):new Color(1,.77f,.18f);
                var velocity=Random.insideUnitCircle*.5f+Vector2.up*.2f;
                c=Color.Lerp(c,Color.white,Random.value*.48f);
                // Alpha carries the shape index; the shader supplies the visible opacity.
                c.a=shape*.25f;
                var item=new ParticleSystem.EmitParams{position=pos,velocity=velocity,startLifetime=Random.Range(.55f,1f),
                    startSize=Random.Range(.07f,.14f),startColor=c};
                sparks.Emit(item,1);emitted++;
            }
        }
        void Trail()
        {
            if(!FX.trail || FX.theme==0 || Time.unscaledTime<trailAfter)return;
            trailAfter=Time.unscaledTime+.033f;
            var p=Input.Cursor;
            if((p-oldPointer).sqrMagnitude>.0002f && p.x>0 && p.x<1 && p.y>0 && p.y<1)Emit(p,2);
            oldPointer=p;
        }
        IEnumerator TestFeedback(string path)
        {
            FX.effects=FX.trail=true;FX.theme=3;
            var load=LoadVoices(path);
            while(!load.IsCompleted)yield return null;
            Trigger("hello");Trigger("head");ClickSound();
            yield return new WaitForSecondsRealtime(.25f);
            Debug.Log($"Voice count={voiceCount} playing={speech.isPlaying} samples={speech.timeSamples} particles={sparks.particleCount}");
            yield return new WaitForSecondsRealtime(2.5f);
            Handle("fx:voice:50");Handle("fx:effect:25");Handle("fx:menu:75");
            Trigger("head");Trigger("head");
            yield return new WaitForSecondsRealtime(.2f);
            Debug.Log($"Voice count={voiceCount} playing={speech.isPlaying} volumes={speech.volume},{impact.volume},{menuClick.volume} emitted={emitted}");
            Handle("fx:unload");
            yield return null;
            Debug.Log($"Voice unloaded={voices.Count==0 && !speech.isPlaying && !speech.clip}");
        }
    }
}
