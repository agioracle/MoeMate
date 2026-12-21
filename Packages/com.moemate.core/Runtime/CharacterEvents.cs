using System;
using System.Collections.Generic;

namespace MoeMate
{
    public readonly struct EventContext
    {
        public readonly string Key;
        public readonly Activity State;
        public readonly Personality Personality;
        public readonly bool Masculine;
        public EventContext(string key,Activity state,Personality personality,bool masculine)
        {Key=key;State=state;Personality=personality;Masculine=masculine;}
    }

    public class EventRule
    {
        public string trigger="random",state="",personality="",style="";
        public bool enabled=true;
        public int chance=100,weight=1;
        public float cooldown;
        public bool Matches(EventContext e)=>enabled && trigger==e.Key &&
            (string.IsNullOrEmpty(state) || state==e.State.ToString()) &&
            (string.IsNullOrEmpty(personality) || personality==e.Personality.ToString()) &&
            (string.IsNullOrEmpty(style) || style==(e.Masculine?"masculine":"standard"));
        public bool Valid()=>chance>=0 && chance<=100 && weight>=1 && weight<=100 &&
            float.IsFinite(cooldown) && cooldown>=0 && cooldown<=86400 &&
            (string.IsNullOrEmpty(state) || Array.IndexOf(Enum.GetNames(typeof(Activity)),state)>=0) &&
            (string.IsNullOrEmpty(personality) || Array.IndexOf(Enum.GetNames(typeof(Personality)),personality)>=0) &&
            (string.IsNullOrEmpty(style) || style=="standard" || style=="masculine");
    }
    public sealed class MessageRule:EventRule
    {
        public string id=Guid.NewGuid().ToString("N"),text="",response="";
        public Prop prop;
        public static readonly string[] Triggers={"random","idle","drag","release","seat","walk","sleep","wake","dance","head","hand","shoulder","food","toy","chat","minecraft","hello","left","right"};
        public bool Check()=>Valid() && Array.IndexOf(Triggers,trigger)>=0 && text!=null && text.Length<=120 &&
            (!string.IsNullOrWhiteSpace(text) || prop!=Prop.None || !string.IsNullOrEmpty(response)) &&
            (string.IsNullOrEmpty(response) || response=="smile" || response=="pose") && Enum.IsDefined(typeof(Prop),prop);
    }
    // Cooldowns belong to a runtime session, never to the serialized rules.
    public sealed class EventPicker
    {
        readonly Dictionary<EventRule,double> until=new();
        readonly Random random;
        public EventPicker(int seed){random=new Random(seed);}
        public void Forget(EventRule rule)=>until.Remove(rule);
        public T Pick<T>(List<T> rules,EventContext context,double now,Predicate<T> filter=null) where T:EventRule
        {
            T choice=null;
            int total=0;
            foreach(var rule in rules){
                if(!rule.Matches(context) || (filter!=null && !filter(rule)) ||
                    (until.TryGetValue(rule,out var end) && now<end) || random.Next(100)>=rule.chance)continue;
                total+=rule.weight;
                if(random.Next(total)<rule.weight)choice=rule;
            }
            if(choice!=null && choice.cooldown>0)until[choice]=now+choice.cooldown;
            return choice;
        }
    }
}
