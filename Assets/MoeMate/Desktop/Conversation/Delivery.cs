using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoeMate.Desktop
{
    // Word alignment is unavailable for generic TTS. Snap estimated clause boundaries
    // to nearby low-energy windows, then evaluate against the player's sample clock.
    public sealed class Delivery
    {
        readonly List<(int end,SpeechPose pose)> clauses=new();
        readonly float[] ends;
        public float Duration{get;}
        static SpeechPose Tone(string line)
        {
            string s=line.ToLowerInvariant();
            bool ask=s.IndexOfAny(new[]{'?','？'})>=0;
            bool sad=s.Contains("sorry") || s.Contains("sad") || s.Contains("worry") || s.Contains("抱歉") ||
                s.Contains("难过") || s.Contains("担心") || s.Contains("不开心") || s.Contains("对不起") || s.Contains("ごめん");
            bool joy=!sad && (s.Contains("thank") || s.Contains("happy") || s.Contains("great") || s.Contains("glad") ||
                s.Contains("谢谢") || s.Contains("开心") || s.Contains("喜欢") || s.Contains("太好") || s.Contains("ありがとう") || s.Contains("❤"));
            bool exclaim=s.Contains("!") || s.Contains("！");
            return new SpeechPose{Smile=joy?.62f:0,Concern=sad?.48f:0,Wonder=ask?.34f:exclaim&&!sad&&!joy?.36f:0,
                Tilt=ask?7:sad?-4:joy?3:0,Nod=ask?-3:sad?3:exclaim?5:2};
        }
        public Delivery(string text,VoiceSample audio)
        {
            int begin=0;
            for(int i=0;i<text.Length;i++){
                if(i+1<text.Length && "。！？!?；;\n.".IndexOf(text[i])<0)continue;
                if(i+1<text.Length && "。！？!?.".IndexOf(text[i+1])>=0)continue;
                string part=text.Substring(begin,i+1-begin).Trim();begin=i+1;
                if(part.Length>0)clauses.Add((i+1,Tone(part)));
                if(clauses.Count>=128)break;
            }
            if(clauses.Count==0)clauses.Add((1,default));
            Duration=audio==null?Mathf.Clamp(text.Length*.085f,1.45f,10):audio.Samples.Length/(float)audio.Channels/audio.Rate;
            ends=new float[clauses.Count];
            for(int i=0;i<ends.Length-1;i++){
                float at=Duration*clauses[i].end/clauses[clauses.Count-1].end;
                float lo=i>0?ends[i-1]:0;
                float hi=Duration*clauses[i+1].end/clauses[clauses.Count-1].end;
                ends[i]=audio==null?at:Quiet(audio,at,Mathf.Min(.32f,.42f*Mathf.Min(at-lo,hi-at)));
            }
            ends[ends.Length-1]=Duration;
        }
        static float Quiet(VoiceSample audio,float at,float radius)
        {
            float best=at,score=float.MaxValue;
            for(float t=at-radius;t<=at+radius;t+=.012f){
                int start=(int)(t*audio.Rate)*audio.Channels;
                int end=Math.Min(start+audio.Rate*audio.Channels/40,audio.Samples.Length);
                float sum=0;
                for(int i=start;i<end;i++)sum+=audio.Samples[i]*audio.Samples[i];
                float cost=sum/Math.Max(1,end-start)+Mathf.Abs(t-at)*.0003f;
                if(cost<score){score=cost;best=t;}
            }
            return best;
        }
        public (int start,int count) Span(float time)
        {
            int i=0;
            while(i+1<ends.Length && ends[i]<=time)i++;
            int begin=i==0?0:clauses[i-1].end;
            return (begin,clauses[i].end-begin);
        }
        public SpeechPose At(float time,float amplitude)
        {
            if(time<0 || time>=Duration)return default;
            int i=0;
            while(i+1<ends.Length && ends[i]<=time)i++;
            float t=time-(i>0?ends[i-1]:0);
            float fade=Mathf.SmoothStep(0,1,Mathf.Min(t/.18f,(ends[i]-time)/.24f));
            var pose=clauses[i].pose;
            pose.Smile*=fade;pose.Concern*=fade;pose.Wonder*=fade;
            pose.Tilt*=fade*(.8f+.2f*Mathf.Cos(t*2));
            pose.Nod=fade*(pose.Nod*Mathf.Exp(-t*1.1f)*Mathf.Sin(t*6)+amplitude*1.4f);
            return pose;
        }
    }
}
