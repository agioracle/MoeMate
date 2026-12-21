using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace MoeMate.Desktop
{
    public sealed partial class Companion
    {
        EventPicker messages=new(Environment.TickCount),sounds=new(Environment.TickCount);
        List<VoiceRule> cues=new();
        AudioSource layer,bubble,typing;
        float startupAt=-1,streamAfter;
        EventContext Context(string trigger)=>new(trigger,dance.Playing?Activity.Dance:behavior.Current.State,Prefs.personality,Options.masculine);
        VoiceRule PickSound(string key,bool layered=false)
        {
            if(cues.Count==0)return null;
            var selected=sounds.Pick(cues,Context(key),Time.unscaledTimeAsDouble,m=>m.layer==layered);
            if(selected==null && (key=="left" || key=="right"))return PickSound("hand",layered);
            return selected;
        }
        bool Cue(string key,AudioSource channel,float volume,bool layered=false)
        {
            if(!channel || Window.Hidden || volume<=0 || cues.Count==0 || (reader.isPlaying || Speaking))return false;
            var line=PickSound(key,layered);
            if(line==null)return false;
            channel.Stop();channel.clip=voices[line.file];channel.volume=volume*line.volume;channel.Play();
            if(trace)Debug.Log($"Cue {key} layer={layered} playing={channel.isPlaying} samples={channel.clip.samples}");
            return true;
        }
        void MenuCue(string key)
        {
            if(!FX.effects || Time.unscaledTime<menuAfter)return;
            menuAfter=Time.unscaledTime+.1f;
            if(!Cue(key,menuClick,FX.menu) && key=="menuButton"){
                menuClick.volume=FX.menu;menuClick.clip=click;menuClick.Play();
            }
        }
        void StreamCue(string key)
        {
            if(!FX.effects || Time.unscaledTime<streamAfter || typing.isPlaying || (reader.isPlaying || Speaking))return;
            streamAfter=Time.unscaledTime+.075f;
            Cue(key,typing,FX.effect);
        }
        void EventTick(int bits)
        {
            if(startupAt>=0 && Time.unscaledTime>=startupAt){startupAt=-1;MenuCue("menuStartup");}
            if((bits&1)!=0)MenuCue("menuOpen");
            if((bits&2)!=0)MenuCue("menuClose");
            if((bits&4)!=0)MenuCue("menuToggle");
            if((bits&8)!=0)MenuCue("menuSlider");
            if((bits&16)!=0)MenuCue("menuDropdown");
            if((bits&32)!=0)StreamCue("chatStream");
            if((bits&64)!=0)MenuCue("menuButton");
        }
        void EditMessage(string json)
        {
            try{
                var payload=JObject.Parse(json);
                if((int?)payload["revision"]!=revision || busy)return;
                var rule=payload["rule"]?.ToObject<MessageRule>();
                if(rule==null)return;
                var rows=Prefs.messages;
                var old=rows.Find(r=>r.id==rule.id);
                switch((string)payload["action"]){
                    case "save":
                        if(!rule.Check())return;
                        if(old==null){
                            if(rows.Count>=CharacterPreferences.MessageLimit)return;
                            rule.id=Guid.NewGuid().ToString("N");rows.Add(rule);
                        }else {rows[rows.IndexOf(old)]=rule;messages.Forget(old);}
                        break;
                    case "remove":if(old==null)return;rows.Remove(old);messages.Forget(old);break;
                    case "toggle":if(old==null)return;old.enabled=!old.enabled;break;
                    case "preview":if(rule.Check())Respond(rule,null,true);return;
                    default:return;
                }
                Save();Refresh();
                if(trace)Debug.Log($"Message library {(string)payload["action"]} count={rows.Count}");
            }catch(JsonException){Debug.LogWarning("Invalid message edit");}
        }
        Prop stateProp;
        Activity propState;
        float previewUntil;
        bool DispatchEvent(string key,GameNotice game=null)
        {
            if(busy || slot.Current==null || Window.Hidden || Prefs.messages.Count==0)return false;
            var item=messages.Pick(Prefs.messages,Context(key),Time.unscaledTimeAsDouble);
            if(item==null && (key=="left" || key=="right"))return DispatchEvent("hand");
            if(item==null)return false;
            if(trace)Debug.Log($"Role event {key} response={item.response} prop={item.prop}");
            return Respond(item,game);
        }
        bool Respond(MessageRule item,GameNotice game,bool preview=false)
        {
            if(item.response=="smile")behavior.EventSmile();
            if(item.response=="pose" && behavior.Current.State==Activity.Idle)behavior.NextPose();
            if(item.prop!=Prop.None){
                previewUntil=preview?Time.unscaledTime+3:0;stateProp=item.prop;propState=Context(item.trigger).State;
            }
            if(string.IsNullOrWhiteSpace(item.text) || ringing!=Notice.None)return false;
            string line=game?.Expand(item.text)??item.text;
            ShowMessage(line,game==null?"randomStream":"minecraftStream");return true;
        }
        void StateObject()
        {
            if(stateProp==Prop.None)return;
            if((previewUntil>0 && Time.unscaledTime>=previewUntil) || (dance.Playing?Activity.Dance:behavior.Current.State)!=propState){
                if(trace)Debug.Log($"Role object hidden {stateProp}");
                stateProp=Prop.None;return;
            }
            props.StateObject(stateProp);
        }
    }
}
