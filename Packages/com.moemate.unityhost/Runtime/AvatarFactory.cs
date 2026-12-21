using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
namespace MoeMate.UnityHost {
    // Providers register before the first scene. Hosts never select concrete formats.
    public static class AvatarFactory {
        static readonly SortedDictionary<string,(Func<string,bool> probe,Func<string,AvatarInspection> inspect)> inspectors=new(StringComparer.Ordinal);
        static readonly Dictionary<string,Func<bool>> availability=new(StringComparer.Ordinal);
        static Func<string,bool,System.Threading.Tasks.Task<GameObject>> propLoader;
        public static void RegisterInspection(string id,Func<string,bool> probe,Func<string,AvatarInspection> inspect)=>inspectors[id]=(probe,inspect);
        public static AvatarInspection Inspect(string path){foreach(var pair in inspectors.Values)if(pair.probe(path))return pair.inspect(path);throw new NotSupportedException("No metadata reader for this character format");}
        public static void RegisterProps(Func<string,bool,System.Threading.Tasks.Task<GameObject>> loader)=>propLoader=loader;
        public static System.Threading.Tasks.Task<GameObject> LoadProp(string path,bool garment=false)=>propLoader!=null?propLoader(path,garment):System.Threading.Tasks.Task.FromException<GameObject>(new NotSupportedException("3D content module unavailable"));
        public static void Availability(string id,Func<bool> available)=>availability[id]=available;
        public static bool IsAvailable(string id)=>providers.ContainsKey(id) && (!availability.TryGetValue(id,out var check) || check());
        static readonly SortedDictionary<string,Func<Camera,IAvatarSession,IAvatarImporter>> providers=new(StringComparer.Ordinal);
        public static void Register(string id,Func<Camera,IAvatarSession,IAvatarImporter> provider){
            if(string.IsNullOrWhiteSpace(id) || provider==null)throw new ArgumentException("Invalid adapter provider");
            providers[id]=provider;
        }
        sealed class MissingImporter:IAvatarImporter {
            public bool Probe(string path)=>true;
            public System.Threading.Tasks.Task<IAvatarSession> LoadAsync(string path,System.Threading.CancellationToken token)=>System.Threading.Tasks.Task.FromException<IAvatarSession>(new NotSupportedException("No character adapter installed"));
        }
        public static AvatarHost Create(Camera camera,IAvatarSession lender=null)=>new AvatarHost(providers.Count==0?new IAvatarImporter[]{new MissingImporter()}:providers.Values.Select(p=>p(camera,lender)).ToArray());
        public static bool CanLoad(string path,Camera camera)=>providers.Any(pair=>IsAvailable(pair.Key) && pair.Value(camera,null).Probe(path));
        public static string[] Available=>providers.Keys.ToArray();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){providers.Clear();inspectors.Clear();availability.Clear();propLoader=null;}
    }
}
