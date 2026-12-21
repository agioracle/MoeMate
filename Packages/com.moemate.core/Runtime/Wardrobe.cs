using System;
using System.Collections.Generic;
using System.Linq;

namespace MoeMate
{
    public sealed class Mount
    {
        public string bone="Head",path;
        public int x,y,z,pitch,yaw,roll,smooth,size=100;
        public bool enabled=true;
        public void Validate()
        {
            if(string.IsNullOrEmpty(path) || !path.EndsWith(".glb",StringComparison.OrdinalIgnoreCase) ||
                !Look.Anchors.Contains(bone) || size<10 || size>300 || smooth<0 || smooth>100 ||
                new[]{x,y,z}.Any(i=>i< -100 || i>100) || new[]{pitch,yaw,roll}.Any(i=>i< -360 || i>360))
                throw new ArgumentException("Invalid attachment");
        }
    }
    public sealed class OutfitPiece
    {
        public string path;
        public int group;
        public bool enabled=true;
        // Exact renderer identities. No scene paths, scripts or name wildcards.
        public List<string> covers=new();
    }

    public sealed class Look
    {
        public static readonly string[] Anchors={"Head","Neck","Chest","Spine","Hips","LeftHand","RightHand","LeftFoot","RightFoot","LeftShoulder","RightShoulder"};
        public int body=100,head=100,legs=100;
        public string garment;
        public int fabric;
        public List<OutfitPiece> pieces=new();
        public void SetPiece(int index,int group,bool enabled)
        {
            if(index<0 || index>=pieces.Count || group<0 || group>8)throw new ArgumentException("Invalid clothing group");
            var target=pieces[index];
            if(enabled && group!=0)foreach(var piece in pieces)if(piece.group==group)piece.enabled=false;
            target.group=group;target.enabled=enabled;
        }
        public void AddPiece(string path)
        {
            if(string.IsNullOrWhiteSpace(path) || !path.EndsWith(".glb",StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Expected clothing GLB");
            var i=pieces.FindIndex(p=>p.path==path);
            if(i>=0){SetPiece(i,pieces[i].group,true);return;}
            if(pieces.Count>=8)throw new ArgumentException("Clothing slots full");
            pieces.Add(new OutfitPiece{path=path});
        }
        public static string PartKey(string[] parts,int i)=>
            parts.Take(i).Count(name=>name==parts[i])+":"+parts[i];
        public IEnumerable<string> Clothing()
        {
            if(!string.IsNullOrEmpty(garment))yield return garment;
            foreach(var item in pieces)if(item.enabled)yield return item.path;
        }
        public HashSet<int> HiddenParts(string[] parts)
        {
            var result=new HashSet<int>(hidden);
            var covered=new HashSet<string>(pieces.Where(p=>p.enabled).SelectMany(p=>p.covers));
            if(covered.Count!=0)for(int i=0;i<parts.Length;i++)if(covered.Contains(PartKey(parts,i)))result.Add(i);
            return result;
        }
        public List<Mount> mounts=new();
        public List<int> hidden=new();
        public Dictionary<int,int> tint=new();
        public void Place(Mount item)
        {
            item.Validate();
            mounts.RemoveAll(m=>m.bone==item.bone);
            mounts.Add(item);
        }
        public void Validate()
        {
            if(pieces==null || pieces.Count>8 || pieces.Any(p=>p==null || string.IsNullOrEmpty(p.path) ||
                !p.path.EndsWith(".glb",StringComparison.OrdinalIgnoreCase) || p.group<0 || p.group>8 ||
                p.covers==null || p.covers.Count>1024 || p.covers.Any(string.IsNullOrEmpty)) ||
                pieces.Where(p=>p.enabled && p.group!=0).GroupBy(p=>p.group).Any(g=>g.Count()>1))
                throw new ArgumentException("Invalid clothing layers");
            if(fabric<0 || fabric>5 || body<30 || body>125 || head<70 || head>270 || legs<60 || legs>135 ||
                mounts==null || mounts.Count>Anchors.Length || hidden==null || tint==null ||
                mounts.Any(m=>m==null) || mounts.Select(m=>m.bone).Distinct().Count()!=mounts.Count ||
                tint.Any(p=>p.Key<0 || p.Value<1 || p.Value>5) || hidden.Any(i=>i<0))
                throw new ArgumentException("Invalid outfit");
            foreach(var m in mounts)m.Validate();
        }
    }
    public sealed class Wardrobe
    {
        public Look current=new();
        public Look[] slots=new Look[8];
        // Only proportions are restored; clothing edits made in chibi mode remain intact.
        public int[] chibiReturn;
        public void Normalize()
        {
            if(slots==null || slots.Length!=8)slots=new Look[8];
            if(chibiReturn!=null && (chibiReturn.Length!=3 || chibiReturn[0]<30 || chibiReturn[0]>125 ||
                chibiReturn[1]<70 || chibiReturn[1]>270 || chibiReturn[2]<60 || chibiReturn[2]>135))chibiReturn=null;
            try{(current??=new()).Validate();}catch(ArgumentException){current=new();}
            for(int i=0;i<8;i++)try{slots[i]?.Validate();}catch(ArgumentException){slots[i]=null;}
        }
    }
}
