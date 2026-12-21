using System;
using System.Collections;
using UnityEngine;

namespace MoeMate.Desktop
{
    public sealed partial class Companion
    {
        Light keyLight;
        LightOptions Lighting=>settings.light;
        float nextLight;
        Color environment;
        bool ambientReady;
        int reportedSamples;
        void LightCommand(string arg)
        {
            string[] p=arg.Split(':');
            int n=p.Length>1?int.Parse(p[1]):0;
            switch(p[0]){
                case "ambient":retries=0;Sense(senseFlags^2);break;
                case "day":Lighting.daylight=!Lighting.daylight;break;
                case "ao":Lighting.ao=!Lighting.ao;break;
                case "bloom":Lighting.bloom=!Lighting.bloom;break;
                case "msaa":Lighting.samples=n;break;
                case "hue":Lighting.hue=n/360f;break;
                case "saturation":Lighting.saturation=n/100f;break;
                case "intensity":Lighting.intensity=n/100f;break;
                case "preset":Lighting.Preset(n);break;
                case "reset":settings.light=new LightOptions();if((senseFlags&2)!=0)Sense(senseFlags^2);break;
            }
            Lighting.Normalize();
            host.Quality(Lighting);
            nextLight=0;UpdateLights();Save();Refresh();
        }
        void UpdateLights()
        {
            if(Time.unscaledTime<nextLight)return;
            nextLight=Time.unscaledTime+.1f;
            bool success=(senseFlags&2)!=0 && metrics[9]==2 && metrics[8]<=10;
            float day=Lighting.daylight?LightOptions.Sun(DateTime.Now.TimeOfDay.TotalHours):1;
            var tint=Color.HSVToRGB(Lighting.hue,Lighting.saturation,1);
            var fill=new Color(.5f,.53f,.59f);
            if(success){
                Color next=new Color(metrics[5],metrics[6],metrics[7]);
                environment=ambientReady?Color.Lerp(environment,next,.15f):next;
                float brightness=Mathf.Lerp(.35f,.7f,environment.grayscale);
                var chroma=environment/Mathf.Max(.1f,environment.maxColorComponent);
                fill=Color.Lerp(Color.white,chroma,.55f)*brightness;
                tint*=Color.Lerp(Color.white,chroma,.24f);
            }
            ambientReady=success;
            RenderSettings.ambientLight=fill*Mathf.Lerp(.7f,1,day);
            if(keyLight){
                keyLight.color=tint*Color.Lerp(new Color(1,.8f,.65f),Color.white,day);
                keyLight.intensity=Lighting.intensity*Mathf.Lerp(.72f,1,day);
            }
            if(reportedSamples!=host.RenderSamples && slot.Current!=null){reportedSamples=host.RenderSamples;Refresh();}
        }
        IEnumerator TestLighting()
        {
            foreach(int samples in new[]{1,2,4,8}){
                Handle("light:preset:2");
                Handle("light:msaa:"+samples);
                yield return new WaitForSecondsRealtime(.65f);
                host.CheckAlpha=true;
                yield return new WaitForSecondsRealtime(.65f);
                Debug.Log($"Lighting requested={samples} supported={host.SupportedSamples} active={host.RenderSamples} coverage={host.Coverage} alpha={host.AlphaError} changed={host.Changed}");
            }
            Handle("light:day");Handle("light:hue:210");Handle("light:saturation:50");Handle("light:intensity:100");
            yield return new WaitForSecondsRealtime(2);
            Debug.Log($"Night light={keyLight?.intensity:F3} ambient={ambientReady}");
            Handle("light:reset");
        }
    }
}
