using System;
using System.Collections.Generic;

namespace MoeMate
{
    [Flags] public enum Notice { None=0, Countdown=1, Alarm=2 }

    public sealed class ClockEntry
    {
        public string id=Guid.NewGuid().ToString("N"),text="",sound="tap";
        public bool timer,enabled=true;
        public int minute=420,days=127,lastDate,seconds=300,remaining,volume=55;
        public long deadline,enabledAt;

        public void Normalize()
        {
            minute=Math.Clamp(minute,0,1439);
            days&=127;
            if(days==0)days=127;
            seconds=Math.Clamp(seconds,1,86400);
            remaining=Math.Clamp(remaining,0,seconds);
            volume=Math.Clamp(volume,0,100);
            text=(text??"").Replace('\n',' ').Replace('\r',' ').Trim();
            if(text.Length>120)text=text.Substring(0,char.IsHighSurrogate(text[119])?119:120);
            sound??="";
            if(!timer || deadline<0 || deadline>253402300799L)deadline=0;
            if(deadline>0)remaining=0;
        }
        public void Restart(long now)
        {
            remaining=0;
            deadline=now+seconds;
        }
        public void Toggle(long now)
        {
            if(!timer){
                enabled=!enabled;
                if(enabled)enabledAt=now;
            }else if(deadline>0){
                remaining=(int)Math.Clamp(deadline-now,1L,seconds);deadline=0;
            }else{
                deadline=now+(remaining==0?seconds:remaining);remaining=0;
            }
        }
        internal bool Due(long now,TimeZoneInfo zone)
        {
            if(timer){
                if(deadline<=0 || deadline>now)return false;
                deadline=0;remaining=0;return true;
            }
            if(!enabled)return false;
            var local=TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(now),zone).DateTime;
            for(int i=0;i<2;i++){
                var day=local.Date.AddDays(-i);
                int key=day.Year*10000+day.Month*100+day.Day;
                if(key<=lastDate || (days & (1<<(((int)day.DayOfWeek+6)%7)))==0)continue;
                var at=day.AddMinutes(minute);
                while(zone.IsInvalidTime(at))at=at.AddMinutes(1);
                var offset=zone.GetUtcOffset(at);
                if(zone.IsAmbiguousTime(at))
                    foreach(var choice in zone.GetAmbiguousTimeOffsets(at))if(choice>offset)offset=choice;
                long unix=new DateTimeOffset(at,offset).ToUnixTimeSeconds();
                if(unix<enabledAt || unix>now || now-unix>=86400)continue;
                lastDate=key;
                return true;
            }
            return false;
        }
    }

    public sealed class Reminders
    {
        // v2 single-task fields are read only during migration.
        public long deadline,enabledAt;
        public int minute=540,days,lastDate;
        public bool bubbles,chinese;
        public List<ClockEntry> items=new();
        public List<string> pending=new();
        public ClockEntry Find(string id)=>items.Find(x=>x.id==id);
        public void Normalize()
        {
            items??=new();pending??=new();
            var seen=new HashSet<string>();
            items.RemoveAll(x=>x==null);
            foreach(var task in items){
                if(!Guid.TryParseExact(task.id,"N",out _) || !seen.Add(task.id)){
                    task.id=Guid.NewGuid().ToString("N");seen.Add(task.id);
                }
                task.Normalize();
            }
            var unique=new HashSet<string>();
            pending.RemoveAll(id=>!seen.Contains(id) || !unique.Add(id));
            if(deadline>0 && deadline<=253402300799L)
                items.Add(new ClockEntry{timer=true,deadline=deadline,sound=""});
            if((days&127)!=0)
                items.Add(new ClockEntry{minute=Math.Clamp(minute,0,1439),days=days&127,lastDate=lastDate,enabledAt=enabledAt,sound=""});
            days=0;deadline=0;enabledAt=0;lastDate=0;
        }
        public void Start(long now,int seconds)
        {
            if(seconds<=0)return;
            var timer=new ClockEntry{timer=true,seconds=seconds};
            timer.Normalize();timer.Restart(now);items.Add(timer);
        }
        public void Schedule(long now,int time,int mask)
        {
            var alarm=new ClockEntry{minute=time,days=mask,enabledAt=now};
            alarm.Normalize();items.Add(alarm);
        }
        public bool Apply(string operation,ClockEntry edit,long now)
        {
            if(edit==null)return false;
            var old=Find(edit.id);
            if(operation=="save"){
                edit.Normalize();
                if(old!=null && old.timer!=edit.timer)return false;
                if(old==null){
                    edit.id=Guid.NewGuid().ToString("N");
                    edit.deadline=0;edit.remaining=0;edit.enabledAt=now;edit.lastDate=0;
                    if(edit.timer)edit.Restart(now);
                    items.Add(edit);
                }else{
                    old.text=edit.text;old.sound=edit.sound;old.volume=edit.volume;
                    if(!old.timer && (old.minute!=edit.minute || old.days!=edit.days)){
                        old.minute=edit.minute;old.days=edit.days;old.enabledAt=now;old.lastDate=0;
                    }
                    if(old.timer && old.seconds!=edit.seconds){
                        old.seconds=edit.seconds;old.remaining=0;
                        if(old.deadline!=0)old.Restart(now);
                    }
                }
                return true;
            }
            if(old==null)return false;
            switch(operation){
                case "toggle":old.Toggle(now);break;
                case "restart" when old.timer:old.Restart(now);break;
                case "stop" when old.timer:old.deadline=0;old.remaining=0;break;
                case "remove":items.Remove(old);break;
                default:return false;
            }
            pending.Remove(old.id);return true;
        }
        public Notice Poll(long now,TimeZoneInfo zone)
        {
            Notice due=Notice.None;
            foreach(var task in items){
                if(!task.Due(now,zone))continue;
                if(!pending.Contains(task.id))pending.Add(task.id);
                due|=task.timer?Notice.Countdown:Notice.Alarm;
            }
            return due;
        }
        public ClockEntry Take()
        {
            if(pending.Count==0)return null;
            var id=pending[0];pending.RemoveAt(0);return Find(id);
        }
    }
}
