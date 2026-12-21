using System;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using MoeMate;
using MoeMate.Flat;

static class Program
{
    static void Check(bool value,string why){
        if(!value)throw new InvalidOperationException(why);
    }
    static async Task Reject(Func<Task> action){
        try{await action();}
        catch(InvalidDataException){return;}
        catch(NotSupportedException){return;}
        throw new Exception("Rejected input was accepted");
    }
    static void Compare(string previous){
        var old=Assembly.LoadFile(Path.GetFullPath(previous));
        var current=typeof(AvatarSlot).Assembly;
        var storage=typeof(AtomicFile).Assembly;
        var flags=BindingFlags.Public|BindingFlags.DeclaredOnly|BindingFlags.Instance|BindingFlags.Static;
        int count=0;
        foreach(var t in old.GetExportedTypes()){
            var type=current.GetType(t.FullName)??storage.GetType(t.FullName);
            Check(type!=null,t.FullName);
            var names=type.GetMembers(flags).Select(m=>m.MemberType+" "+m).ToHashSet();
            foreach(var member in t.GetMembers(flags)){
                Check(names.Contains(member.MemberType+" "+member),t.Name+" "+member);
                count++;
            }
        }
        Console.WriteLine($"PASS {count} public member signatures (Core and Storage)");
    }
    static async Task Main(string[] args){
        if(args.Length>1)Compare(args[1]);
        using var host=new AvatarHost(new FlatImporter(new ModelResources(args[0])));
        await host.SwitchAsync("Puff.moe2d");
        var actor=(IRasterAvatar)host.Current;
        Check(actor.Info.Name=="Puff" && host.Missing(Feature.Humanoid|Feature.Mouth)==Feature.Humanoid,"capabilities");
        var rgba=new byte[actor.Width*actor.Height*4];
        actor.Render(rgba);
        for(int i=0;i<rgba.Length/4;i++){
            bool hit=actor.HitTest((i%actor.Width+.5f)/actor.Width,(i/actor.Width+.5f)/actor.Height,out _);
            Check(hit==(rgba[4*i+3]!=0),"alpha");
        }
        var resting=(byte[])rgba.Clone();
        for(int i=0;i<20;i++)actor.ApplyFrame(new AvatarFrame{Delta=.05f,HoverRegion="head"});
        actor.Render(rgba);Check(!rgba.SequenceEqual(resting),"hover face response");
        actor.ApplyFrame(new AvatarFrame{Delta=0});
        actor.Render(rgba);Check(rgba.SequenceEqual(resting),"paused hover release");
        Check(actor.Set(new Channel(ChannelKind.Parameter,"ParamMouthOpenY"),1)==Support.Missing,"unknown channel");
        Check(actor.Set(actor.Info.Channels[0],.8f)==Support.Applied,"artist channel");
        Check(actor.Play("hop",0,true,0)==Support.Applied,"motion");
        for(int i=0;i<10;i++)actor.ApplyFrame(new AvatarFrame{Delta=.04f,Dragging=true});
        Check(actor.TryAnchor("seat",out float x,out float y) && x>.5f && y>.16f,"spring and anchor");
        await Reject(()=>host.SwitchAsync("other.vrm"));
        await Reject(()=>host.SwitchAsync("../Puff.moe2d"));
        await Reject(()=>host.SwitchAsync("Puff.moe2d",_=>throw new InvalidDataException("cancel")));
        Check(host.Current==actor && actor.HitTest(.5f,.5f,out _),"rollback");
        using var stream=new MemoryStream();
        using(var zip=new ZipArchive(stream,ZipArchiveMode.Create,true)){
            using var f=zip.CreateEntry("next.moe2d").Open();
            f.Write(Encoding.UTF8.GetBytes("Moe2D1|Next|CC5533|A|B"));
        }
        stream.Position=0;
        using var second=new AvatarHost(new FlatImporter(ModelResources.OpenArchive(stream,CancellationToken.None)));
        await second.SwitchAsync("next.moe2d");
        Check(second.Current.Info.Name=="Next","archive");
        host.Clear();
        actor.Render(rgba);
        Check(rgba.All(b=>b==0),"release");
        Console.WriteLine("PASS .NET: 16384 alpha hits, nonstandard channels, spring, anchor, rollback, zip, release");
    }
}
