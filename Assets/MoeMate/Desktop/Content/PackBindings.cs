using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace MoeMate.Desktop
{
    // Keep the complete window catalog. Each consumer chooses its own character.
    public sealed class PackBindings
    {
        readonly Dictionary<string,PackEntry> entries;
        readonly string root,prefix;
        public PackBindings(string directory,IEnumerable<PackEntry> packs)
        {
            root=directory;
            prefix=Path.Combine(root,"objects")+Path.DirectorySeparatorChar;
            entries=packs.ToDictionary(p=>p.id,StringComparer.Ordinal);
        }
        public static bool Allows(PackEntry pack,string identity)=>
            pack.enabled && (pack.scene=="all" || identity!=null &&
                string.Equals(pack.scene,identity,StringComparison.OrdinalIgnoreCase));

        // The v1 content-addressed layout encodes the logical pack ID in every saved path.
        // Only accept an exact object path. Never infer IDs from arbitrary external filenames.
        public PackEntry Find(string path,string kind,string identity)
        {
            if(path==null || !path.StartsWith(prefix,StringComparison.Ordinal))return null;
            var parts=path.Substring(prefix.Length).Split(Path.DirectorySeparatorChar);
            if(parts.Length!=(kind=="voice"?2:3) || parts[0].Length!=64 || !parts[0].All(Uri.IsHexDigit) ||
                !entries.TryGetValue(parts[1],out var pack) || pack.kind!=kind || !Allows(pack,identity))return null;
            return pack;
        }
        public bool Managed(string path)=>path!=null && path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.Ordinal);
        public string Resolve(string path,string kind,string identity)
        {
            if(!Managed(path))return path;
            var pack=Find(path,kind,identity);
            if(pack==null)return null;
            string current=pack.Resolve(root);
            return kind=="voice"?Path.GetDirectoryName(current):current;
        }
        // The caller supplies a detached copy. Never remove preferences when an extension is paused.
        public Look ResolveOutfit(Look copy,string identity)
        {
            foreach(var mount in copy.mounts)mount.path=Resolve(mount.path,"accessory",identity);
            copy.mounts.RemoveAll(m=>m.path==null);
            copy.pieces.RemoveAll(p=>!p.enabled);
            foreach(var p in copy.pieces)p.path=Resolve(p.path,"garment",identity);
            copy.pieces.RemoveAll(p=>p.path==null);
            copy.garment=Resolve(copy.garment,"garment",identity);
            return copy;
        }
    }
}
