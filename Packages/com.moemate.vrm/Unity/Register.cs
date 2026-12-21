using UnityEngine;
[assembly: UnityEngine.Scripting.AlwaysLinkAssembly]
namespace MoeMate.Vrm {
    static class RegisterDesktopAdapter {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register(){
            UnityHost.AvatarFactory.Register("vrm",(camera,lender)=>new VrmImporter(camera,lender));
            UnityHost.AvatarFactory.RegisterProps(StaticProp.Load);
            UnityHost.AvatarFactory.RegisterInspection("vrm",p=>System.IO.Path.GetExtension(p).Equals(".vrm",System.StringComparison.OrdinalIgnoreCase),p=>{
                var m=VrmImporter.Inspect(p);return new AvatarInspection{info=m.info,bytes=m.bytes,meshes=m.meshes,bones=m.bones,expressions=m.expressions};
            });
        }
    }
}
