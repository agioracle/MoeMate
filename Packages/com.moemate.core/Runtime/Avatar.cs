using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MoeMate
{
    [Flags]
    public enum Feature
    {
        None=0, Gaze=1, Blink=2, Mouth=4, Expression=8, Motion=16,
        Physics=32, Parts=64, HitAreas=128, Humanoid=256, Pose=512
    }
    public enum Support { Applied, Approximate, Missing, Denied }
    public enum ChannelKind { Expression, Parameter, Part, Motion, HitArea, Anchor }

    public readonly struct Channel
    {
        public readonly ChannelKind Kind;
        public readonly string Id;
        public readonly float Min, Max, Default;
        public Channel(ChannelKind kind, string id, float min=0, float max=1, float initial=0)
        {
            Kind=kind; Id=id; Min=min; Max=max; Default=initial;
        }
    }

    public sealed class AvatarInfo
    {
        public string Format, Name, Author, License, Source, Fingerprint;
        public long Triangles;
        public Feature Features;
        public InteractionFeature Interactions;
        public IReadOnlyList<Channel> Channels = Array.Empty<Channel>();
        public IReadOnlyList<string> Warnings = Array.Empty<string>();
        public byte[] Thumbnail;
    }

    // Normalized viewport (bottom left origin). Gaze is signed, other weights are 0..1.
    public enum MotionLayer { Full, Upper, Lower, Face }
    public struct SpeechPose
    {
        public float Smile,Concern,Wonder,Nod,Tilt;
    }

    public struct AvatarFrame
    {
        public RigResponse Rig;
        public int PreviewRole;
        public float PreviewWeight;
        public SpeechPose Speech;
        public bool Masculine,Entrance;
        public float ForceX,ForceY;
        public float Seconds, Delta, GazeX, GazeY, Blink, Mouth, MouthWide, MouthRound, Zoom, SeatHeight, SeatOffset, Spine, SpineWeight, HeadWeight, EyeWeight;
        public bool Dragging, Sitting, Touching;
        // Optional semantic hover; explicit press and drag retain priority.
        public string HoverRegion;
        // Uses the same native window attachment as Sitting; ignored while detached.
        public bool WindowProne;
        public float PlaybackSpeed,WindowPixels,ContactX,ContactY,CursorX,CursorY;
        public MotionLayer Layer;
        public Motion Motion;
        public DancePose Dance;
        public bool DanceClip;
        public float ClipTime,OffsetX,OffsetY;
        public Reaction Reaction;
        public bool AutoExpressions;
    }

    public interface IAvatarSession : IDisposable
    {
        AvatarInfo Info { get; }
        void SetVisible(bool visible);
        void ApplyFrame(in AvatarFrame frame);
        Support Set(in Channel channel, float value);
        Support Play(string group, int index, bool loop, float fadeSeconds);
        void Stop(float fadeSeconds);
        bool HitTest(float x, float y, out string region);
        bool TryAnchor(string id, out float x, out float y);
    }

    public interface IAvatarImporter
    {
        bool Probe(string path);
        Task<IAvatarSession> LoadAsync(string path, CancellationToken token);
    }

    // A Cubism adapter resolves model3.json references through this restricted source.
    public interface IModelResources
    {
        Task<byte[]> ReadRelativeAsync(string relativePath, CancellationToken token);
    }
    public interface ILayered2DImporter : IAvatarImporter
    {
        Task<IAvatarSession> LoadModelAsync(IModelResources resources, string entry, CancellationToken token);
    }

    // All calls and continuations on the host thread. Candidates start invisible.
    public sealed class AvatarSlot : IDisposable
    {
        readonly IAvatarImporter[] importers;
        CancellationTokenSource pending;
        bool disposed;
        public IAvatarSession Current { get; private set; }
        public AvatarSlot(params IAvatarImporter[] importers) => this.importers=importers;

        public Task<bool> SwitchAsync(string path)=>SwitchAsync(path,null);

        // Validate and initialise the hidden candidate while the live session still owns its resources.
        public Task<bool> SwitchAsync(string path,Action<IAvatarSession> prepare)=>SwitchAsync(path,prepare,null);

        // A synchronous, non-reentrant commit can reject a fully initialized candidate.
        // No render tick occurs between SetVisible and the transfer of ownership.
        public async Task<bool> SwitchAsync(string path,Action<IAvatarSession> prepare,Action<IAvatarSession> commit)
        {
            if (disposed) throw new ObjectDisposedException(nameof(AvatarSlot));
            Cancel();
            var adapter=Array.Find(importers, a=>a.Probe(path));
            if (adapter==null) throw new NotSupportedException("No adapter for this file.");
            using var request=new CancellationTokenSource();
            pending=request;
            IAvatarSession next=null;
            try
            {
                next=await adapter.LoadAsync(path,request.Token);
                request.Token.ThrowIfCancellationRequested();
                if (next?.Info==null) throw new InvalidOperationException("Incomplete avatar");
                prepare?.Invoke(next);
                request.Token.ThrowIfCancellationRequested();
                next.SetVisible(true);
                request.Token.ThrowIfCancellationRequested();
                commit?.Invoke(next);
                var old=Current;
                Current=next;
                next=null;
                old?.Dispose();
                return true;
            }
            catch (OperationCanceledException) when (request.IsCancellationRequested) { return false; }
            finally
            {
                if (pending==request) pending=null;
                next?.Dispose();
            }
        }
        public void Cancel() { pending?.Cancel(); }
        public void Clear() { Cancel(); var old=Current; Current=null; old?.Dispose(); }
        public void Dispose() { disposed=true; Clear(); }
    }
}
