using System;
using System.Threading.Tasks;

namespace MoeMate
{
    // Composable host with a single handoff point for desktop, embedded players and headless tools.
    public sealed class AvatarHost : IDisposable
    {
        readonly AvatarSlot slot;
        public AvatarHost(params IAvatarImporter[] adapters){
            if(adapters==null || adapters.Length==0 || Array.Exists(adapters,a=>a==null))
                throw new ArgumentException("Register at least one adapter",nameof(adapters));
            slot=new AvatarSlot((IAvatarImporter[])adapters.Clone());
        }

        public IAvatarSession Current=>slot.Current;

        public Task<bool> SwitchAsync(string path,Action<IAvatarSession> prepare=null)=>
            SwitchAsync(path,prepare,null);

        public Task<bool> SwitchAsync(string path,Action<IAvatarSession> prepare,Action<IAvatarSession> commit)=>
            slot.SwitchAsync(path,candidate=>{
                var info=candidate.Info;
                if(string.IsNullOrWhiteSpace(info.Format) || info.Channels==null)
                    throw new InvalidOperationException("Missing format or channels");
                foreach(var channel in info.Channels){
                    if(string.IsNullOrWhiteSpace(channel.Id) || !float.IsFinite(channel.Min) ||
                       !float.IsFinite(channel.Max) || !float.IsFinite(channel.Default) ||
                       channel.Default<channel.Min || channel.Default>channel.Max)
                        throw new InvalidOperationException("Invalid channel "+channel.Id);
                }
                prepare?.Invoke(candidate);
                candidate.ApplyFrame(new AvatarFrame{Zoom=1,PlaybackSpeed=1});
            },commit);
        public bool Supports(Feature requested)=>Current!=null && (Current.Info.Features&requested)==requested;
        public Feature Missing(Feature requested)=>requested & ~(Current?.Info.Features??Feature.None);
        public void Cancel()=>slot.Cancel();
        public void Clear()=>slot.Clear();
        public void Dispose()=>slot.Dispose();
    }

    // Bottom-left origin. Straight-alpha RGBA in row-major order.
    public interface IRasterAvatar : IAvatarSession
    {
        int Width {get;}
        int Height {get;}
        void Render(byte[] rgba);
    }
}
