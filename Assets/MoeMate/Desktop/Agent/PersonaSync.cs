using System;
namespace MoeMate.Desktop
{
    public enum PersonaChoice { Automatic, Local, Agent }
    public enum PersonaChange { None, Push, Pull, Conflict }
    public static class PersonaSync
    {
        public static string Normalize(string value)=>(value??"").Replace("\r\n","\n").Trim();
        public static string Body(string markdown){
            string text=Normalize(markdown);
            if(text.StartsWith("---\n",StringComparison.Ordinal)){
                int end=text.IndexOf("\n---",4,StringComparison.Ordinal);
                if(end>=0)text=text.Substring(end+4).TrimStart('\n');
            }
            return Normalize(text);
        }
        public static PersonaChange Compare(string baseline,string local,string agent,PersonaChoice choice=PersonaChoice.Automatic)
        {
            local=Normalize(local);agent=Normalize(agent);
            if(local==agent)return PersonaChange.None;
            if(choice==PersonaChoice.Local)return PersonaChange.Push;
            if(choice==PersonaChoice.Agent)return PersonaChange.Pull;
            if(baseline==null){
                if(local.Length==0)return PersonaChange.Pull;
                if(agent.Length==0 || agent=="You are a warm personal AI companion.")return PersonaChange.Push;
                return PersonaChange.Conflict;
            }
            baseline=Normalize(baseline);
            if(local==baseline)return PersonaChange.Pull;
            if(agent==baseline)return PersonaChange.Push;
            return PersonaChange.Conflict;
        }
    }
    public sealed class PersonaConflict : InvalidOperationException
    {
        public string Local {get;}
        public string Agent {get;}
        public PersonaConflict(string local,string agent):base("Persona changed in MoeMate and Agent. Choose a version in Chat settings."){Local=local;Agent=agent;}
    }
}
