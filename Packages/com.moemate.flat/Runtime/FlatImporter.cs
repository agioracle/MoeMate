using System;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace MoeMate.Flat
{
    // Self-contained reference adapter. The descriptor names the artist's two expression channels.
    public sealed class FlatImporter : ILayered2DImporter
    {
        readonly IModelResources resources;
        public FlatImporter(IModelResources source)=>resources=source;
        public bool Probe(string path)=>path?.EndsWith(".moe2d",StringComparison.OrdinalIgnoreCase)==true;
        public Task<IAvatarSession> LoadAsync(string path,CancellationToken token)=>LoadModelAsync(resources,path,token);
        public async Task<IAvatarSession> LoadModelAsync(IModelResources source,string path,CancellationToken token){
            if(!Probe(path))throw new NotSupportedException(path);
            var data=await source.ReadRelativeAsync(path,token);
            token.ThrowIfCancellationRequested();
            if(data.Length>512)throw new InvalidDataException("Descriptor too large");
            var fields=new UTF8Encoding(false,true).GetString(data).Trim().Split('|');
            if(fields.Length!=5 || fields[0]!="Moe2D1" || fields[3]==fields[4] ||
               Array.Exists(fields,string.IsNullOrWhiteSpace) || fields[2].Length!=6 ||
               !uint.TryParse(fields[2],System.Globalization.NumberStyles.AllowHexSpecifier,null,out uint tint))
                throw new InvalidDataException("Invalid Moe2D descriptor");
            using var hash=SHA256.Create();
            var info=new AvatarInfo{Format="Moe2D1",Name=fields[1],Source=path,
                Fingerprint=BitConverter.ToString(hash.ComputeHash(data)).Replace("-",""),
                Features=Feature.Blink|Feature.Mouth|Feature.Gaze|Feature.Expression|Feature.HitAreas|Feature.Motion,
                Interactions=InteractionFeature.HeadPat|InteractionFeature.EyeGaze,
                Warnings=new[]{"This 2D character uses a face response instead of arm IK"},
                Channels=new[]{new Channel(ChannelKind.Parameter,fields[3]),new Channel(ChannelKind.Expression,fields[4]),
                    new Channel(ChannelKind.HitArea,"face"),new Channel(ChannelKind.Anchor,"head"),new Channel(ChannelKind.Anchor,"seat"),new Channel(ChannelKind.Motion,"hop")}};
            return new FlatSession(info,tint);
        }
    }

    sealed class FlatSession : IRasterAvatar
    {
        public AvatarInfo Info {get;}
        public int Width=>128;
        public int Height=>128;
        readonly uint color;
        AvatarFrame pose;
        bool shown,disposed,loop;
        float talk,joy,time=-1,lean,velocity,fade,comfort;
        float Center=>58+(pose.Sitting?-10:0)+(time<0?0:16*MathF.Sin(MathF.PI*time));
        public FlatSession(AvatarInfo info,uint tint){Info=info;color=tint;}
        public void SetVisible(bool visible)=>shown=visible && !disposed;
        public void Dispose(){shown=false;disposed=true;}
        public void ApplyFrame(in AvatarFrame frame){
            bool release=pose.HoverRegion!=null && frame.HoverRegion==null;
            pose=frame;
            float dt=Math.Clamp(frame.Delta,0,.05f);
            if(release && dt<=0)comfort=0;
            comfort=Math.Clamp(comfort+(frame.HoverRegion=="head"?4:-2)*dt,0,1);
            velocity+=(100*((frame.Dragging?8:0)-lean)-16*velocity)*dt;
            lean+=velocity*dt;
            if(time>=0 && (time+=dt)>=1)time=loop?time-1:-1;
            if(fade>0 && (fade-=dt)<=0)time=-1;
        }
        public Support Set(in Channel c,float value){
            if(disposed || !float.IsFinite(value))return Support.Denied;
            value=Math.Clamp(value,0,1);
            if(c.Kind==ChannelKind.Parameter && c.Id==Info.Channels[0].Id)talk=value;
            else if(c.Kind==ChannelKind.Expression && c.Id==Info.Channels[1].Id)joy=value;
            else return Support.Missing;
            return Support.Applied;
        }
        public Support Play(string group,int index,bool repeat,float seconds){
            if(disposed)return Support.Denied;
            if(group!="hop" || index!=0)return Support.Missing;
            loop=repeat;time=fade=0;
            return seconds>0?Support.Approximate:Support.Applied;
        }
        public void Stop(float seconds){loop=false;fade=seconds;if(!(seconds>0))time=-1;}
        public bool TryAnchor(string id,out float x,out float y){
            x=(64+lean)/Width;y=(Center+(id=="crown"?60:id=="head"?0:-41))/Height;
            return !disposed && (id=="seat" || id=="head" || id=="origin" || id=="crown");
        }
        public bool HitTest(float x,float y,out string region){
            region=null;
            if(!shown || !(x>=0 && x<1 && y>=0 && y<1) || Pixel((int)(x*Width),(int)(y*Height))==0)return false;
            region="face";return true;
        }
        static bool Inside(float x,float y,float w,float h)=>x*x/(w*w)+y*y/(h*h)<=1;
        // Colors include an opaque alpha byte. The same mask gates pointer hits.
        uint Pixel(int px,int py){
            float x=px-64-lean,y=py-Center-comfort*2,a=Math.Abs(x);
            bool head=Inside(x,y,47,41);
            const uint ink=0x372848ff;
            if(!head && !Inside(a-23,y-36,13,26))return 0;
            if(!head && Inside(a-23,y-40,7,16))return 0xffadbeff;
            if(Inside(x,y+9,39,28)){
                float eyeX=Math.Abs(x-4*Math.Clamp(pose.GazeX,-1,1))-17,eyeY=y-3*Math.Clamp(pose.GazeY,-1,1);
                float blink=Math.Clamp(Math.Max(pose.Blink,comfort*.72f),0,1);
                if(Inside(eyeX,eyeY,4,7-6*blink))return ink;
                if(Inside(a-26,y+10,7,3+Math.Max(joy,comfort)*2))return 0xff9bb1ff;
                if(Inside(x,y+12-.06f*joy*x*x,6,1+7*Math.Clamp(Math.Max(talk,pose.Mouth),0,1)))return ink;
                return 0xfff5e4ff;
            }
            return (color<<8)|255;
        }
        public void Render(byte[] rgba){
            if(rgba.Length!=Width*Height*4)throw new ArgumentException("RGBA size");
            if(!shown){Array.Clear(rgba,0,rgba.Length);return;}
            int i=0;
            for(int y=0;y<Height;y++)for(int x=0;x<Width;x++){
                uint c=Pixel(x,y);
                rgba[i++]=(byte)(c>>24);rgba[i++]=(byte)(c>>16);rgba[i++]=(byte)(c>>8);rgba[i++]=(byte)c;
            }
        }
    }
}
