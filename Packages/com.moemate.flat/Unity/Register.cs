using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
[assembly: UnityEngine.Scripting.AlwaysLinkAssembly]
namespace MoeMate.Flat {
    sealed class DesktopFlat : IAvatarImporter {
        readonly Camera camera;
        public DesktopFlat(Camera camera)=>this.camera=camera;
        public bool Probe(string path)=>path?.EndsWith(".moe2d",StringComparison.OrdinalIgnoreCase)==true;
        public async Task<IAvatarSession> LoadAsync(string path,CancellationToken token){
            var full=Path.GetFullPath(path);
            var importer=new FlatImporter(new ModelResources(Path.GetDirectoryName(full)));
            var actor=await importer.LoadAsync(Path.GetFileName(full),token);
            try{token.ThrowIfCancellationRequested();actor.Info.Source=full;return new UnityHost.RasterSession((IRasterAvatar)actor,camera);}
            catch{actor.Dispose();throw;}
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()=>UnityHost.AvatarFactory.Register("flat",(camera,lender)=>new DesktopFlat(camera));
    }
}
