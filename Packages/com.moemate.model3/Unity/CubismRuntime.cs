using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
[assembly: UnityEngine.Scripting.AlwaysLinkAssembly]
namespace MoeMate.Model3 {
    // An authorized SDK integration registers a backend before importing a model.
    // No Cubism SDK types cross the public engine boundary.
    public static class CubismRuntime {
        static Func<Camera,IModel3Backend> factory;
        static Lease active;
        public static bool Available=>factory!=null;
        public static IDisposable Register(Func<Camera,IModel3Backend> backend){
            if(backend==null)throw new ArgumentNullException(nameof(backend));
            factory=backend;return active=new Lease();
        }
        sealed class Lease:IDisposable {
            public void Dispose(){if(ReferenceEquals(active,this)){factory=null;active=null;}}
        }
        sealed class Importer:IAvatarImporter {
            readonly Camera camera;
            public Importer(Camera camera)=>this.camera=camera;
            public bool Probe(string path)=>path?.EndsWith(".model3.json",StringComparison.OrdinalIgnoreCase)==true;
            public async Task<IAvatarSession> LoadAsync(string path,CancellationToken token){
                var backend=factory?.Invoke(camera);
                if(backend==null)throw new NotSupportedException("Live2D runtime unavailable");
                string full=Path.GetFullPath(path);
                var importer=new Model3Importer(new ModelResources(Path.GetDirectoryName(full)),backend);
                var session=await importer.LoadAsync(Path.GetFileName(full),token);
                try{
                    token.ThrowIfCancellationRequested();
                    if(session?.Info==null)throw new InvalidDataException("Incomplete Cubism session");
                    session.Info.Source=full;
                    return session;
                }catch{session?.Dispose();throw;}
            }
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){factory=null;active=null;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void RegisterImporter(){
            UnityHost.AvatarFactory.Register("model3",(camera,lender)=>new Importer(camera));
            UnityHost.AvatarFactory.Availability("model3",()=>Available);
        }
    }
}
