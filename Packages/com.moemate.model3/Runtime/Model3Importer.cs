using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace MoeMate.Model3
{
    // The optional backend receives only the checked in-memory resource set.
    public interface IModel3Backend
    {
        Task<IAvatarSession> CreateAsync(string entry,IReadOnlyDictionary<string,byte[]> resources,CancellationToken token);
    }
    public sealed class Model3Importer : ILayered2DImporter
    {
        readonly IModelResources source;
        readonly IModel3Backend backend;
        public Model3Importer(IModelResources source,IModel3Backend backend){
            this.source=source;
            this.backend=backend;
        }
        public bool Probe(string path)=>path?.EndsWith(".model3.json",StringComparison.OrdinalIgnoreCase)==true;
        public Task<IAvatarSession> LoadAsync(string path,CancellationToken token)=>LoadModelAsync(source,path,token);
        public async Task<IAvatarSession> LoadModelAsync(IModelResources files,string entry,CancellationToken token){
            if(!Probe(entry))throw new NotSupportedException(entry);
            var blobs=new Dictionary<string,byte[]>(StringComparer.Ordinal);
            string root=entry.Substring(0,entry.LastIndexOf('/')+1);
            long total=0;
            async Task<byte[]> Add(string path,string extension){
                if(string.IsNullOrWhiteSpace(path) || !path.EndsWith(extension,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Expected "+extension+" resource");
                if(blobs.TryGetValue(path,out var prior))return prior;
                token.ThrowIfCancellationRequested();
                var bytes=await files.ReadRelativeAsync(path,token);
                if(bytes.Length==0 || (total+=bytes.Length)>96*1024*1024 || blobs.Count>=512)
                    throw new InvalidDataException("Model budget exceeded");
                blobs[path]=bytes;
                return bytes;
            }
            var json=await Add(entry,".model3.json");
            if(json.Length>1048576)throw new InvalidDataException("Oversized manifest");
            var doc=JObject.Parse(new UTF8Encoding(false,true).GetString(json),new JsonLoadSettings{
                DuplicatePropertyNameHandling=DuplicatePropertyNameHandling.Error});
            if((int?)doc["Version"]!=3 || !(doc["FileReferences"] is JObject refs) ||
               !(refs["Textures"] is JArray textures) || textures.Count==0 || textures.Count>32)
                throw new InvalidDataException("Missing model3 references");
            var moc=await Add(root+(string)refs["Moc"],".moc3");
            if(moc.Length<4 || Encoding.ASCII.GetString(moc,0,4)!="MOC3")throw new InvalidDataException("Invalid moc3 header");
            foreach(var name in textures)await Add(root+(string)name,".png");
            foreach(var item in new[]{"Physics","Pose","DisplayInfo","UserData"})
                if(refs[item]!=null)await Add(root+(string)refs[item],".json");
            if(refs["Expressions"] is JArray expressions)
                foreach(var exp in expressions)await Add(root+(string)exp["File"],".exp3.json");
            if(refs["Motions"] is JObject groups)
                foreach(var group in groups.Properties())
                    foreach(var motion in (JArray)group.Value)await Add(root+(string)motion["File"],".motion3.json");
            token.ThrowIfCancellationRequested();
            if(backend==null)throw new NotSupportedException("No Cubism runtime registered");
            return await backend.CreateAsync(entry,blobs,token);
        }
    }
}
