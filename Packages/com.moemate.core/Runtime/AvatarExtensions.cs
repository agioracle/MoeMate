using System.Threading.Tasks;
namespace MoeMate {
    public interface IAvatarWardrobe { string[] Parts{get;} string[] Materials{get;} string[] Bones{get;} Task Wear(Look next); string Inspection(); }
    public interface IAvatarStepScale { float CyclePixels{get;} }
    public interface IAvatarDanceTime { float Time{get;} }
    public interface IAvatarContactStats { string Touch{get;} int SupportLeg{get;} float TargetError{get;} float SolvedError{get;} }
    public interface IAvatarSeatDepth { float CameraDepth{get;} }
    public interface IAvatarMouthProbe { float ShapeWeight(); }
    public interface IAvatarFirstFrame { int CheckPixels(); }
}
