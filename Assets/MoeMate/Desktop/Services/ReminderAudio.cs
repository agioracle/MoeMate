using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace MoeMate.Desktop
{
    public sealed partial class Companion
    {
        AudioSource bell;
        int bellTicket;
        void StopBell()
        {
            bellTicket++;
            if(!bell)return;
            bell.Stop();
            if(bell.clip)Destroy(bell.clip);
            bell.clip=null;
        }

        // A short, unpitched knock with a quiet interval between repeats.
        static VoiceSample Knock()
        {
            var samples=new float[48000];
            var random=new System.Random(73);
            float v=0;
            for(int i=0;i<3600;i++){
                v=v*.86f+((float)random.NextDouble()-.5f)*.62f;
                samples[i]=Mathf.Clamp(v,-1,1)*MathF.Exp(-i/820f);
            }
            return new VoiceSample{Rate=24000,Channels=1,Samples=samples};
        }
        async void PlayBell(ClockEntry entry,bool repeat)
        {
            StopBell();
            if(entry.volume==0 || string.IsNullOrEmpty(entry.sound))return;
            int ticket=bellTicket;
            VoiceSample sound=null;
            bool custom=entry.sound!="tap";
            float gain=1;
            if(!custom && repeat && FX.voice>0){
                var selected=PickSound("alarm");
                if(selected!=null){
                    var clip=voices[selected.file];
                    float[] pcm=new float[clip.samples*clip.channels];
                    if(clip.GetData(pcm,0)){
                        gain=FX.voice*selected.volume;
                        sound=new VoiceSample{Samples=pcm,Rate=clip.frequency,Channels=clip.channels};
                        if(trace)Debug.Log("Cue alarm from pack");
                    }
                }
            }
            if(custom){
                string path=entry.sound;
                try{
                    if(!Path.IsPathRooted(path) || !string.Equals(Path.GetExtension(path),".wav",StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException();
                    var read=Task.Run(()=>{
                        using var file=File.OpenRead(path);
                        return VoiceSample.Read(file);
                    });
                    if(await Task.WhenAny(read,Task.Delay(3000))!=read)throw new TimeoutException();
                    sound=await read;
                }catch(Exception){
                    if(!this || ticket!=bellTicket)return;
                    Debug.LogWarning("Reminder WAV unavailable");
                    if(!repeat){Say("Invalid WAV","无法读取 WAV",true);return;}
                }
            }
            if(!this || ticket!=bellTicket)return;
            try{
                bool fallback=custom && sound==null;
                sound??=Knock();
                if(!bell){bell=gameObject.AddComponent<AudioSource>();bell.playOnAwake=false;bell.spatialBlend=0;}
                if(repeat && sound.Samples.Length<sound.Rate*sound.Channels*2)
                    Array.Resize(ref sound.Samples,sound.Rate*sound.Channels*2);
                bell.clip=MakeClip("Reminder",sound);
                bell.volume=gain*entry.volume*.01f;bell.loop=repeat;bell.Play();
                if(trace)Debug.Log($"Bell start custom={custom} fallback={fallback} repeat={repeat} samples={bell.clip.samples} volume={entry.volume}");
                // Keep the visual notice until explicitly acknowledged.
                int duration=repeat?30000:Mathf.CeilToInt(1000*bell.clip.length)+250;
                if(trace){
                    await Task.Delay(180);
                    if(!this || ticket!=bellTicket)return;
                    Debug.Log($"Bell playback playing={bell.isPlaying} position={bell.timeSamples}");
                    duration-=180;
                }
                await Task.Delay(duration);
                if(this && ticket==bellTicket)StopBell();
            }catch(Exception){if(this && ticket==bellTicket){StopBell();Debug.LogWarning("Reminder output unavailable");}}
        }
    }
}
