using System;
using UnityEngine;
namespace MoeMate.Desktop
{
    public sealed partial class Companion
    {
        long nextPoll;
        float untilMessage=8,visibleFor;
        Notice ringing;
        Reminders Clock=>settings.reminders;
        static long Now=>DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        void ClockPanel(bool open=false,bool countdown=false)
        {
            Panels.Reminders(Newtonsoft.Json.JsonConvert.SerializeObject(new{
                Clock.items,Clock.bubbles,Clock.chinese,active=alert?.id,Clock.pending
            }),countdown?2:open?1:0);
        }
        void ClockCommand(string json)
        {
            try{
                var payload=Newtonsoft.Json.Linq.JObject.Parse(json);
                string op=(string)payload["op"];
                var item=payload["task"]?.ToObject<ClockEntry>();
                if(op=="ack" && item!=null){
                    if(alert?.id==item.id)Dismiss();
                    else if(Clock.pending.Remove(item.id)){Save();ClockPanel();}
                    return;
                }
                if(op=="preview"){
                    if(alert==null && item!=null){item.Normalize();PlayBell(item,false);}
                    return;
                }
                if(op=="quiet"){if(alert==null)StopBell();return;}
                if(!Clock.Apply(op,item,Now))return;
                if(alert?.id==item.id && op!="save")Dismiss();
                else if(alert==null)StopBell();
                Save();ClockPanel();
                if(trace)Debug.Log($"Clock action {op} tasks={Clock.items.Count}");
            }catch(Newtonsoft.Json.JsonException){Debug.LogWarning("Invalid clock action");}
        }
        ClockEntry alert;
        void ShowNext()
        {
            alert=Clock.Take();
            if(alert==null)return;
            ringing=alert.timer?Notice.Countdown:Notice.Alarm;
            string text=alert.text;
            if(text.Length==0)text=Clock.chinese?(alert.timer?"倒计时结束":"提醒时间到了"):Tr(alert.timer?"Timer finished":"Reminder");
            Notifications.Notice(text,true);
            visibleFor=0;streamEnd=0;
            PlayBell(alert,true);
            if(alert.volume>0 && alert.sound=="tap" && FX.effects)Cue("alarmStream",typing,FX.effect*alert.volume*.01f);
            if(trace)Debug.Log($"Reminder due={ringing} unix={Now} queued={Clock.pending.Count}");
        }
        void Dismiss()
        {
            bool active=alert!=null;
            if(active)StopBell();
            else if(visibleFor!=0 && FX.effects)Cue("bubbleClose",bubble,FX.effect);
            streamEnd=0;
            alert=null;ringing=Notice.None;visibleFor=0;Notifications.Notice(null,false);
            if(active){ShowNext();Save();ClockPanel();}
            untilMessage=UnityEngine.Random.Range(5f,10f);
        }
        void Say(string en,string zh,bool explicitRequest=false)
        {
            if(ringing!=Notice.None || (!explicitRequest && (!Clock.bubbles || visibleFor>0)))return;
            ShowMessage(Clock.chinese?zh:Tr(en),"randomStream");
            if(trace)Debug.Log("Message "+(Clock.chinese?"zh":"en")+" "+en);
        }
        float streamEnd;
        string streamKey;
        void ShowMessage(string text,string key)
        {
            if(string.IsNullOrEmpty(text))return;
            int speed=key=="minecraftStream"?35:25;
            Notifications.Message(text,speed);visibleFor=10;
            streamEnd=Time.unscaledTime+text.Length/(float)speed;streamKey=key;
            if(FX.effects)Cue("bubbleOpen",bubble,FX.effect);
        }
        void UpdateMessages()
        {
            if(slot.Current==null || busy || probe!=null)return;
            long now=Now;
            if(nextPoll!=now)
            {
                nextPoll=now;
                var due=Clock.Poll(now,TimeZoneInfo.Local);
                if(due!=Notice.None || (alert==null && Clock.pending.Count>0)){
                    if(alert==null)ShowNext();
                    Save();ClockPanel();
                }
            }
            if(ringing!=Notice.None || Window.Hidden || Input.Paused)return;
            if(visibleFor>0){
                if(Time.unscaledTime<streamEnd)StreamCue(streamKey);
                if(visibleFor<=Time.unscaledDeltaTime)Dismiss();else visibleFor-=Time.unscaledDeltaTime;
                return;
            }
            if(!Clock.bubbles || (untilMessage-=Time.unscaledDeltaTime)>0)return;
            untilMessage=UnityEngine.Random.Range(5f,10f);
            if(life.Busy)return;
            if(DispatchEvent("random"))return;
            if(UnityEngine.Random.value>.6f)return;
            switch(behavior.Current.State)
            {
                case Activity.Idle:
                    if(temperament.Feeling==Feeling.Drowsy)Say("Getting sleepy…","有点困了……");
                    else if(Prefs.personality==Personality.Playful)Say("Want to play catch?","要一起玩球吗？");
                    else Say("How is your day going?","今天过得怎么样？");
                    break;
                case Activity.Seat:Say("A nice spot to sit.","这里坐着真舒服。");break;
            }
        }
    }
}
