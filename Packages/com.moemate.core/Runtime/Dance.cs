using System;

namespace MoeMate
{
    public sealed class DanceSettings
    {
        public const int Slots=24;
        public float threshold=.01f,interval=15,transition=2;
        public int count=20,pin=-1;
        public bool cycle=true,queue,sync=true;
        public System.Collections.Generic.List<string> allowedApps=new();
        public const double LeadSeconds=1.5,PollSeconds=.05;
        public bool CanAutoDance(bool listening,bool signal,bool matchingApp)
            =>listening && signal && (allowedApps.Count==0 || matchingApp);
        public void ToggleApp(string id)
        {
            if(string.IsNullOrEmpty(id))allowedApps.Clear();
            else if(!allowedApps.Remove(id) && allowedApps.Count<128 && id.Length<=255)allowedApps.Add(id);
        }
        public void Normalize()
        {
            allowedApps??=new();
            var unique=new System.Collections.Generic.HashSet<string>();
            allowedApps.RemoveAll(id=>string.IsNullOrWhiteSpace(id) || id.Length>255 || !unique.Add(id));
            if(allowedApps.Count>128)allowedApps.RemoveRange(128,allowedApps.Count-128);
            count=Math.Clamp(count,1,Slots);
            if(pin<0 || pin>=count)pin=-1;
            threshold=float.IsFinite(threshold)?Math.Clamp(threshold,.002f,.5f):.01f;
            interval=float.IsFinite(interval)?Math.Clamp(interval,3,120):15;
            transition=float.IsFinite(transition)?Math.Clamp(transition,.1f,5):2;
        }
    }
    // RMS onsets have capture timestamps. Polling and display frame rate are independent.
    public sealed class Pulse
    {
        readonly double[] periods=new double[7],sorted=new double[7];
        double last=-1;
        int count;
        float loud,quiet,hold;
        public bool Active {get;private set;}
        public float Bpm {get;private set;}
        public double Last=>last;
        public void Update(float dt,float peak,float threshold,double now,double onset=-1)
        {
            dt=Math.Clamp(dt,0,.2f);
            if(peak>=threshold)hold=.23f;
            else hold=Math.Max(0,hold-dt);
            if(hold>0){if(peak>=threshold)loud+=dt;quiet=0;}
            else if(peak<threshold*.6f){loud=0;quiet+=dt;}
            if(!Active && (loud>=.12f || (count>=1 && hold>0 && onset>=0)))Active=true;
            if(quiet>=1.35f){Active=false;count=0;Bpm=0;last=-1;}
            if(last>=0 && now-last>2){count=0;Bpm=0;last=-1;}
            if(onset<0 || onset<=last)return;
            double gap=onset-last;
            if(last>=0 && gap>=.26 && gap<=1.1)
            {
                if(gap>.9)gap*=.5;
                if(gap<.32)gap*=2;
                periods[count++%periods.Length]=gap;
                int n=Math.Min(count,periods.Length);
                Array.Copy(periods,sorted,n);
                Array.Sort(sorted,0,n);
                if(n>=3)Bpm=(float)(60/sorted[n/2]);
            }
            last=onset;
        }
    }

    public struct DancePose
    {
        public float blend,phase,mix;
        public int slot,previous;
    }

    // A self-contained sample lets late joiners recover without replaying controls.
    public sealed class DanceSnapshot
    {
        public long stamp,startAt,sequence;
        public bool AcceptAfter(DanceSnapshot previous,long now)
        {
            if(!Fresh(now) || sequence<0 || !float.IsFinite(position+rate+duration+elapsed+beats+pose.phase+pose.blend+pose.mix) ||
                duration<0 || position<0 || rate<0 || rate>2 || !Enum.IsDefined(typeof(MotionLayer),layer))return false;
            if(previous==null || !previous.Fresh(now))return true;
            return stamp>=previous.stamp && (sequence==0 && previous.sequence==0?stamp>previous.stamp:sequence>previous.sequence);
        }
        public bool linked,playing,paused;
        public DancePose pose;
        public float elapsed,beats,position,rate,duration;
        public MotionLayer layer;
        public string path,hash;
        public bool Started(long now)=>playing || (startAt>0 && now>=startAt);
        public float Age(long now)=>paused || !Started(now)?0:Math.Clamp((now-(playing?stamp:startAt))/1000f,0,.25f);
        public float ClipAt(float age)=>duration>0?(position+age*rate)%duration:0;
        public bool Fresh(long now)=>now>=stamp-250 && now-stamp<=1500;
    }

    public sealed class DanceClock
    {
        public DancePose Pose;
        public float Elapsed {get;private set;}
        public bool Playing {get;private set;}
        public float Seconds {get;private set;}
        public void Seek(float fraction,DanceSettings settings)
        {
            Elapsed=Math.Clamp(fraction,0,1)*settings.interval;
            Pose.phase=Elapsed*1.75f%8;
        }
        public void Follow(DanceSnapshot snapshot,long now,bool interrupt)
        {
            float age=snapshot.Age(now);
            Playing=snapshot.Started(now) && !interrupt;
            Pose=snapshot.pose;
            if(!Playing)Pose.blend=0;
            Pose.phase=(Pose.phase+snapshot.beats*age)%8;
            Elapsed=snapshot.elapsed+age;
        }
        public void Select(int index)
        {
            Elapsed=0;
            if(index==Pose.slot)return;
            Pose.previous=Pose.slot;Pose.slot=index;Pose.mix=0;
        }
        public void Tick(DanceSettings settings,float dt,bool requested,bool interrupt,bool paused,float bpm,float beatAge)
        {
            dt=Math.Clamp(dt,0,.1f);
            Playing=requested && !interrupt;
            if(interrupt){Pose.blend=0;return;}
            if(paused && Playing)return;
            float fade=dt/settings.transition;
            Pose.blend=Playing?Math.Min(1,Pose.blend+fade):Math.Max(0,Pose.blend-fade);
            if(Pose.blend==0){Elapsed=Seconds=Pose.phase=0;return;}
            if(settings.pin>=0)Select(settings.pin);
            else if(Pose.slot>=settings.count || (Playing && settings.cycle && Elapsed>=settings.interval))
                Select((Pose.slot+1)%settings.count);
            Pose.mix=Math.Min(1,Pose.mix+fade);
            Seconds+=dt;Elapsed+=dt;
            float rate=bpm>0?bpm/60:1.75f;
            Pose.phase=(Pose.phase+dt*rate)%8;
            if(bpm>0 && beatAge>=0 && beatAge<.2f){
                float difference=beatAge*rate-Pose.phase;
                Pose.phase=(8+Pose.phase+(difference-MathF.Round(difference))*Math.Min(1,dt*6))%8;
            }
        }
    }
}
