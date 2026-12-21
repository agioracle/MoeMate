using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace MoeMate.Desktop
{
    public static class Words
    {
        public static readonly string[] Codes={"en","zh-Hans","zh-Hant","ja","ko","de","es","fr","pl","ru","tr","uk","kk"};
        public static readonly string[] Names={"English","简体中文","繁體中文","日本語","한국어","Deutsch","Español","Français","Polski","Русский","Türkçe","Українська","Қазақша"};
        public static string Translate(System.Collections.Generic.IReadOnlyDictionary<string,string> words,string key){
            if(key==null)return null;
            if(words!=null && words.TryGetValue(key,out var exact))return exact;
            int gap=key.IndexOf("    ",StringComparison.Ordinal);
            if(gap>=0 && words!=null && words.TryGetValue(key.Substring(0,gap),out var title))return title+key.Substring(gap);
            return key;
        }
        public static Dictionary<string,string> Read(string language)
        {
            int i=Math.Max(0,Array.IndexOf(Codes,language));
            var result=new Dictionary<string,string>();
            var asset=Resources.Load<TextAsset>("Interface");
            if(!asset)return result;
            foreach(var line in asset.text.Split('\n'))
            {
                if(string.IsNullOrWhiteSpace(line))continue;
                var fields=line.TrimEnd('\r').Split('|');
                result.Add(fields[0],fields.Length>i && !string.IsNullOrWhiteSpace(fields[i])?fields[i]:fields[0]);
            }
            if(i==0){
                result["Tour language"]="Welcome to MoeMate! You can change the interface language later in Settings.";
                result["Tour library"]="Right-click your companion. Choose Switch character to import a VRM. Drag your companion to move them.";
                result["Tour actions"]="Hover over your companion to chat, feed, play, dance or start a timer.";
                result["Tour edge"]="Enable edge hiding in Desktop. Drag to the left or right edge and release. Click the star or the menu bar icon to bring your companion back.";
                result["Tour time"]="Press R to set alarms and timers. Replay this guide from Settings → General → Quick start.";
                result["Reset scope"]="Reset desktop, appearance, sound, lighting and dance. Clear hiding rules and stop capture. Keep characters, outfits, messages, reminders, language and chat settings. Undo before quitting.";
            }
            string Get(string key)=>result.TryGetValue(key,out var word)?word:key;
            foreach(var ext in new[]{"VRM","VRMA","GLB"})
                result["Import "+ext+"…"]=Get("Import")+" "+ext+"…";
            result["Use GLB"]=Get("Use")+" GLB";
            result["Orbit   ·   Built in"]="Orbit   ·   "+Get("Built in");
            result["Pet / hold hands"]=Get("Pet")+" / "+Get("hold hands");
            result["Wake / Stop"]=Get("Wake")+" / "+Get("Stop");
            result["Find nearby window"]=Get("Find a nearby window");
            result["Night rest   23–07"]=Get("Night rest   23:00 – 07:00");
            result["Active frame limit"]=Get("Active FPS limit");
            result["Custom prop is a toy"]=Get("Use custom GLB as a toy");
            result["Cancel import"]=Get("Cancel");
            result["Cancelled"]=Get("Cancel");
            result["Enabled"]=Get("Enable");
            for(int j=1;j<=3;j++)result["Preset "+j]=Get("Preset")+" "+j;
            return result;
        }
    }
    public sealed partial class Companion
    {
        Dictionary<string,string> text;
        string Tr(string key)=>Words.Translate(text,key);
        bool tuningVisible;
        float nextStats;
        System.Collections.IEnumerator TestLanguages()
        {
            Handle("large");
            Handle("theme:1");
            Handle("character");
            foreach(var code in Words.Codes)
            {
                Handle("language:"+code);
                yield return new WaitForSecondsRealtime(1.2f);
                Debug.Log($"Locale {code} name={Tr("Character")} count={text.Count} channels={slot.Current.Info.Channels.Count}");
            }
            Handle("language:zh-Hans");
        }
        void ApplyStyle()
        {
            text=Words.Read(settings.language);
            Panels.Style(JsonConvert.SerializeObject(text),settings.theme,settings.large);
        }
        int[] Parameters()=>new[]{
            Mathf.RoundToInt(100*settings.headBlend),Mathf.RoundToInt(100*settings.eyeBlend),
            Mathf.RoundToInt(100*settings.spineBlend),Mathf.RoundToInt(100*(profile?.zoom??settings.demoZoom)),
            Mathf.RoundToInt(1000*Options.idleTransitionTime)};
        void ApplyParameters(int[] values)
        {
            if(values==null || values.Length!=5)return;
            settings.headBlend=Mathf.Clamp01(values[0]/100f);
            settings.eyeBlend=Mathf.Clamp01(values[1]/100f);
            settings.spineBlend=Mathf.Clamp01(values[2]/100f);
            float scale=Mathf.Clamp(values[3]/100f,.4f,1.15f);
            if(profile==null)settings.demoZoom=scale;else profile.zoom=scale;
            Options.idleTransitionTime=Mathf.Clamp(values[4],100,3000)/1000f;
        }
        void ShowTuning(bool open)
        {
            if(slot.Current==null || (!open && !tuningVisible))return;
            string state=Tr(behavior.Current.State.ToString());
            string details=$"{ModelStats}\n{state}   ·   {Screen.width}×{Screen.height}   ·   {1/Mathf.Max(.001f,Time.unscaledDeltaTime):F0} fps";
            tuningVisible=Panels.Tuning(JsonConvert.SerializeObject(new{details,values=Parameters(),saved=Array.ConvertAll(Prefs.presets,x=>x?.Length==5)}),open);
        }
    }
}
