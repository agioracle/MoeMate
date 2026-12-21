using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace MoeMate
{
    // One read budget per candidate. Paths must be relative to the chosen, trusted directory.
    public sealed class ModelResources : IModelResources
    {
        const int MaxFile=32*1024*1024;
        readonly string folder;
        readonly Dictionary<string,byte[]> archive;
        int remaining;
        public ModelResources(string root,int limit=96*1024*1024){
            folder=Path.GetFullPath(root);
            CheckLink(folder);
            remaining=limit;
        }
        ModelResources(){archive=new Dictionary<string,byte[]>(StringComparer.OrdinalIgnoreCase);}
        static void CheckLink(string path){
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Link not allowed");
        }
        static string[] Parts(string path){
            if(string.IsNullOrEmpty(path) || path.Length>512 || path.IndexOfAny(new[]{'\\',':','%','?','#','\0'})>=0)
                throw new InvalidDataException("Invalid model resource");
            var parts=path.Split('/');
            foreach(var part in parts)
                if(part.Length==0 || part=="." || part.EndsWith(".",StringComparison.Ordinal) || part.EndsWith(" ",StringComparison.Ordinal))
                    throw new InvalidDataException("Invalid path segment");
            return parts;
        }
        void Reserve(long size){
            if(size<1 || size>MaxFile || size>remaining)throw new InvalidDataException("Model budget exceeded");
            remaining-=(int)size;
        }
        static byte[] Read(Stream input,int size,CancellationToken token){
            byte[] data=new byte[size];
            for(int used=0;used<size;){
                token.ThrowIfCancellationRequested();
                int n=input.Read(data,used,Math.Min(65536,size-used));
                if(n==0)throw new EndOfStreamException();
                used+=n;
            }
            if(input.ReadByte()!=-1)throw new InvalidDataException("Length mismatch");
            return data;
        }
        public static ModelResources OpenArchive(Stream source,CancellationToken token,int limit=96*1024*1024){
            if(!source.CanSeek || source.Length>limit)throw new InvalidDataException("Archive too large");
            var resources=new ModelResources{remaining=limit};
            using var zip=new ZipArchive(source,ZipArchiveMode.Read,true);
            if(zip.Entries.Count>512)throw new InvalidDataException("Too many resources");
            foreach(var item in zip.Entries){
                token.ThrowIfCancellationRequested();
                if(item.FullName.EndsWith("/",StringComparison.Ordinal) && item.Length==0)continue;
                Parts(item.FullName);
                if((item.ExternalAttributes>>28 & 15)==10 || resources.archive.ContainsKey(item.FullName))
                    throw new InvalidDataException("Duplicate or linked resource");
                resources.Reserve(item.Length);
                using var input=item.Open();
                resources.archive.Add(item.FullName,Read(input,(int)item.Length,token));
            }
            return resources;
        }
        public Task<byte[]> ReadRelativeAsync(string path,CancellationToken token)=>Task.Run(()=>{
            var parts=Parts(path);
            if(archive!=null){
                if(!archive.TryGetValue(path,out var blob))throw new FileNotFoundException(path);
                return (byte[])blob.Clone();
            }
            string file=folder;
            CheckLink(file);
            foreach(var part in parts){file=Path.Combine(file,part);CheckLink(file);}
            using var input=File.OpenRead(file);
            long size=input.Length;
            lock(this)Reserve(size);
            return Read(input,(int)size,token);
        },token);
    }
}
