using System;
using System.IO;
using System.Text;

namespace MoeMate
{
    public sealed class FeedbackOptions
    {
        public bool effects,trail;
        public int theme;
        public float voice=1,effect=1,menu=1;
        public void Normalize()
        {
            theme=Math.Clamp(theme,0,3);
            float Volume(float v)=>float.IsFinite(v)?Math.Clamp(v,0,1):0;
            voice=Volume(voice);effect=Volume(effect);menu=Volume(menu);
        }
    }
    // Event clips are short local PCM speech. Do not hand arbitrary file URIs to a media player.
    public sealed class VoiceSample
    {
        public int Rate,Channels;
        public float[] Samples;
        public static VoiceSample Read(Stream source,bool synthesized=false)
        {
            using var r=new BinaryReader(source,Encoding.ASCII,true);
            if(source.Length<44 || source.Length>(synthesized?18874368:2097152) || r.ReadUInt32()!=0x46464952 ||
                r.ReadUInt32()!=source.Length-8 || r.ReadUInt32()!=0x45564157)throw new InvalidDataException("Expected WAV");
            int hz=0,channels=0;
            while(source.Length-source.Position>=8)
            {
                uint key=r.ReadUInt32();
                int size=r.ReadInt32();
                if(size<0 || size>source.Length-source.Position)throw new InvalidDataException("Invalid chunk length");
                long next=source.Position+size+(size&1);
                if(key==0x20746d66){
                    if(size<16 || r.ReadInt16()!=1)throw new InvalidDataException("Expected PCM");
                    channels=r.ReadInt16();hz=r.ReadInt32();
                    if(channels<1 || channels>2 || hz<8000 || hz>48000 || r.ReadInt32()!=hz*channels*2 ||
                       r.ReadInt16()!=channels*2 || r.ReadInt16()!=16)throw new InvalidDataException("Expected 16-bit PCM");
                }
                if(key==0x61746164){
                    if(hz==0 || size==0 || size%(2*channels)!=0 || size>hz*channels*(synthesized?180:20))
                        throw new InvalidDataException("Invalid duration");
                    var values=new float[size/2];
                    for(int i=0;i<values.Length;i++)values[i]=r.ReadInt16()/32768f;
                    return new VoiceSample{Rate=hz,Channels=channels,Samples=values};
                }
                source.Position=next;
            }
            throw new InvalidDataException("No samples");
        }
    }
}
