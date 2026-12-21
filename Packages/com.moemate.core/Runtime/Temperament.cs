using System;

namespace MoeMate
{
    public enum Personality { Balanced, Playful, Quiet, Shy }
    public enum Feeling { Calm, Curious, Happy, Bashful, Drowsy, Asleep }

    public sealed class CharacterPreferences
    {
        public Wardrobe wardrobe=new();
        public RigResponse rig=new();
        public HoverOptions hover=new();
        public string persona="";
        public Personality personality;
        public bool nearbySeat,nightRest,idleSaver;
        public string propPath,voicePath;
        public bool propToy,restoreVoice;
        public System.Collections.Generic.List<MessageRule> messages=new();
        public const int MessageLimit=128;
        public int[][] presets=new int[3][];
        public float bond;
        public int frameLimit=60;
        public void Normalize()
        {
            (wardrobe??=new()).Normalize();
            (rig??=new()).Normalize();
            (hover??=new()).Normalize();
            messages??=new();
            var ids=new System.Collections.Generic.HashSet<string>();
            messages.RemoveAll(m=>m==null || !m.Check());
            if(messages.Count>MessageLimit)messages.RemoveRange(MessageLimit,messages.Count-MessageLimit);
            foreach(var m in messages)if(!Guid.TryParseExact(m.id,"N",out _) || !ids.Add(m.id))m.id=Guid.NewGuid().ToString("N");
            if(presets==null || presets.Length!=3)presets=new int[3][];
            if(!Enum.IsDefined(typeof(Personality),personality))personality=Personality.Balanced;
            bond=float.IsFinite(bond)?Math.Clamp(bond,0,1):0;
            if(frameLimit!=24 && frameLimit!=30 && frameLimit!=60)frameLimit=60;
        }
    }

    // Only preferences and affinity persist. Transient emotions belong to one session.
    public sealed class Temperament
    {
        readonly CharacterPreferences preferences;
        float joy,shy,contactCooldown,quiet,seatDelay=12;
        bool nightSleep;
        public Feeling Feeling {get;private set;}
        public bool SeekSeat {get;private set;}
        public bool Rest {get;private set;}
        public bool Rise {get;private set;}
        public float Pace=>preferences.personality==Personality.Playful?1.3f:
            preferences.personality==Personality.Quiet?.72f:1;
        public Temperament(CharacterPreferences preferences)=>this.preferences=preferences;

        public void Reward(bool touch)
        {
            Attention();
            if(touch && contactCooldown>0)return;
            contactCooldown=2.5f;
            preferences.bond=Math.Min(1,preferences.bond+(touch?.01f:.025f));
            joy=Math.Min(1,joy+(touch?.55f:.82f));
            if(touch && preferences.personality==Personality.Shy)
                shy=1-.6f*preferences.bond;
        }
        public void Attention(){quiet=0;seatDelay=12;nightSleep=false;}
        public void Tick(float dt,Activity state,bool occupied,int hour,ref Reaction r)
        {
            dt=Math.Clamp(dt,0,.1f);
            contactCooldown=Math.Max(0,contactCooldown-dt);
            joy=Math.Max(0,joy-dt*.12f);
            shy=Math.Max(0,shy-dt*.32f);
            SeekSeat=Rest=Rise=false;
            bool night=hour>=23 || hour<7;
            if(occupied)Attention();
            else if(state==Activity.Idle && dt>0)
            {
                nightSleep=false;
                quiet+=dt;
                seatDelay-=dt;
                if(preferences.nightRest && night && quiet>=30){Rest=nightSleep=true;quiet=0;}
                else if(preferences.nearbySeat && seatDelay<=0){SeekSeat=true;seatDelay=20;}
            }
            else if(state==Activity.Sleep)
            {
                if(nightSleep && (!night || !preferences.nightRest)){Rise=true;Attention();}
            }
            else if(state!=Activity.Idle)Attention();
            if(state==Activity.Sleep)Feeling=Feeling.Asleep;
            else if(shy>.1f)Feeling=Feeling.Bashful;
            else if(joy>.18f)Feeling=Feeling.Happy;
            else if(r.Fatigue>.72f || r.Yawn>.3f)Feeling=Feeling.Drowsy;
            else if(Math.Abs(r.Scan)>.08f || r.Bounce>0)Feeling=Feeling.Curious;
            else Feeling=Feeling.Calm;
            r.Bashful=shy;
            r.Delight=Math.Max(r.Delight,joy*(.45f+.3f*preferences.bond));
            r.Scan*=Pace;
        }
    }
}
