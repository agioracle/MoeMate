using System;
using NUnit.Framework;
using MoeMate.Desktop;
namespace MoeMate.Tests
{
    public class ReminderTests
    {
        static long U(int month,int day,int hour,int minute)=>new DateTimeOffset(2026,month,day,hour,minute,0,TimeSpan.Zero).ToUnixTimeSeconds();
        [Test] public void MigrateLegacyScheduleAndTimerOnce()
        {
            var cfg=Settings.Parse(@"{""reminders"":{""deadline"":2222,""minute"":405,""days"":31,""lastDate"":20261215,""bubbles"":true}}");
            var clock=cfg.reminders;
            clock.Normalize();
            Assert.AreEqual(2,clock.items.Count);
            Assert.AreEqual(2222,clock.items[0].deadline);
            Assert.AreEqual(405,clock.items[1].minute);
            Assert.AreEqual(31,clock.items[1].days);
            Assert.AreEqual(20261215,clock.items[1].lastDate);
            Assert.IsTrue(clock.bubbles && clock.items.TrueForAll(x=>x.sound==""));
        }
        [Test] public void SimultaneousTasksAreAcknowledgedIndividually()
        {
            var clock=new Reminders();
            long now=U(12,17,7,0);
            clock.Schedule(now-60,420,8);clock.Schedule(now-60,420,8);
            clock.Start(now-1,1);clock.Start(now-1,1);
            Assert.AreEqual(Notice.Alarm|Notice.Countdown,clock.Poll(now,TimeZoneInfo.Utc));
            Assert.AreEqual(4,clock.pending.Count);
            Assert.AreSame(clock.items[0],clock.Take());
            clock.Apply("remove",clock.items[1],now);
            Assert.AreEqual(2,clock.pending.Count);
            Assert.AreSame(clock.items[1],clock.Take());
            Assert.AreSame(clock.items[2],clock.Take());
            Assert.IsNull(clock.Take());
            Assert.AreEqual(Notice.None,clock.Poll(now+1,TimeZoneInfo.Utc));
        }
        [Test] public void EditingTextPreservesDeadlineAndOtherTasks()
        {
            var clock=new Reminders();
            clock.Start(100,300);clock.Start(100,600);
            var a=clock.items[0];
            clock.Apply("save",new ClockEntry{id=a.id,timer=true,text=" Water ",seconds=300,volume=143},115);
            Assert.AreEqual(400,a.deadline);Assert.AreEqual("Water",a.text);Assert.AreEqual(100,a.volume);
            clock.Apply("toggle",a,130);Assert.AreEqual(270,a.remaining);
            clock.Apply("toggle",a,160);Assert.AreEqual(430,a.deadline);
            clock.Apply("restart",a,180);Assert.AreEqual(480,a.deadline);
            clock.Apply("stop",a,181);Assert.AreEqual(0,a.deadline);Assert.AreEqual(0,a.remaining);
            Assert.AreEqual(700,clock.items[1].deadline);
        }
        [Test] public void DisabledAlarmsDoNotCatchUpAndQueueSurvivesRestart()
        {
            var clock=new Reminders();
            long now=U(12,17,7,0);
            clock.Schedule(now-60,420,0);
            clock.Apply("toggle",clock.items[0],now-30);
            clock.Poll(now,TimeZoneInfo.Utc);
            clock.Apply("toggle",clock.items[0],now+5);
            Assert.AreEqual(Notice.None,clock.Poll(now+10,TimeZoneInfo.Utc));
            var cfg=Settings.Parse(@"{""reminders"":{""items"":[{""id"":""01010101010101010101010101010101"",""text"":""Tea""}],""pending"":[""unknown"",""01010101010101010101010101010101"",""01010101010101010101010101010101""]}}");
            Assert.AreEqual("Tea",cfg.reminders.Take().text);Assert.IsNull(cfg.reminders.Take());
        }
        [Test] public void RestoredCountdownFiresOnlyOnce()
        {
            var clock=Settings.Parse(@"{""reminders"":{""deadline"":2000}}").reminders;
            Assert.AreEqual(Notice.None,clock.Poll(1999,TimeZoneInfo.Utc));
            Assert.AreEqual(Notice.Countdown,clock.Poll(5010,TimeZoneInfo.Utc));
            Assert.AreEqual(Notice.None,clock.Poll(5011,TimeZoneInfo.Utc));
        }
        [Test] public void WeekdayAcrossMidnightAndSimultaneousDeadline()
        {
            var timer=new Reminders();
            timer.Schedule(U(12,17,10,0),1439,8);
            timer.Start(U(12,17,23,58),60);
            Assert.AreEqual(Notice.Countdown|Notice.Alarm,timer.Poll(U(12,18,0,15),TimeZoneInfo.Utc));
            Assert.AreEqual(Notice.None,timer.Poll(U(12,18,23,59),TimeZoneInfo.Utc));
        }
        [Test] public void ClockChangesNeverDuplicateAndSkippedMinuteIsRecovered()
        {
            var zone=TimeZoneInfo.FindSystemTimeZoneById("America/New_York");
            var t=new Reminders();
            t.Schedule(U(3,7,23,0),150,64);
            Assert.AreEqual(Notice.Alarm,t.Poll(U(3,8,7,0),zone));
            t.Schedule(U(10,31,23,0),90,64);
            Assert.AreEqual(Notice.Alarm,t.Poll(U(11,1,5,30),zone));
            Assert.AreEqual(Notice.None,t.Poll(U(11,1,6,30),zone));
        }
    }
}
