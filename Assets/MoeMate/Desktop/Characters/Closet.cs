using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEngine;

namespace MoeMate.Desktop
{
    static partial class MenuModel
    {
        public static object Closet(IAvatarWardrobe rig,Wardrobe w,bool pending,bool undo,object[] packs)
        {
            var l=w.current;
            object Pick(string label,string key,int selected,int[] values)=>Item(label,children:values.Select(v=>Item(v.ToString(),"wear:"+key+":"+v,v==selected)).ToArray());
            string[] palette={"Original","Rose","Ice","Violet","Amber","Mint"};
            var layers=new List<object>();
            if(l.pieces.Count<8)layers.Add(Item("Add clothing layer…","wearFile:layer:"));
            for(int i=0;i<l.pieces.Count;i++){
                var piece=l.pieces[i];
                string label=Path.GetFileNameWithoutExtension(piece.path);
                layers.Add(Item($"{i+1} · {label}",literal:true,children:new[]{
                    Item("Enabled","wear:piece:"+i,piece.enabled),
                    Item("Exclusive group",children:Enumerable.Range(0,9).Select(g=>
                        Item(g==0?"Stack freely":"#"+g,$"wear:group:{i}:{g}",piece.group==g)).ToArray()),
                    Item("Hide while worn",children:rig.Parts.Select((name,j)=>
                        Item($"{j+1} · {name}",$"wear:cover:{i}:{j}",piece.covers.Contains(Look.PartKey(rig.Parts,j)),literal:true)).ToArray()),
                    Item("Remove","wear:removePiece:"+i)}));
            }
            var items=new List<object>{
                Item("Body proportions",children:new[]{
                    Item("Chibi","wear:chibi",l.body==30 && l.head==270 && l.legs==60),
                    Item("Original","wear:normal"),
                    Pick("Body %","body",l.body,new[]{30,50,70,85,100,110,125}),
                    Pick("Head %","head",l.head,new[]{70,85,100,115,130,150,200,270}),
                    Pick("Legs %","legs",l.legs,new[]{60,75,90,100,110,125,135})}),
                Item("Skinned clothing",children:new[]{Item("Import clothing GLB…    ⇧G","wearFile:garment:"),
                    Item(l.garment==null?"None":Path.GetFileName(l.garment),"wear:undress",l.garment!=null,literal:true)}),
                Item("Clothing layers",children:layers),
                Item("Fabric tint",children:palette.Select((label,j)=>Item(label,"wear:fabric:"+j,l.fabric==j)).ToArray()),
                Item("Attach GLB…",children:rig.Bones.Select(b=>Item(b,"wearFile:add:"+b+":",l.mounts.Any(a=>a.bone==b))).ToArray())
            };
            int[] offset={-30,-20,-15,-10,-5,-2,0,2,5,10,15,20,30},angle={-180,-90,-45,-15,0,15,45,90,180};
            foreach(var m in l.mounts){
                string b=m.bone+":";
                items.Add(Item(m.bone+" · "+Path.GetFileName(m.path),literal:true,children:new[]{
                    Item("Enabled","wear:toggle:"+m.bone,m.enabled),
                    Item("Move to",children:rig.Bones.Select(name=>Item(name,"wear:move:"+b+name,m.bone==name)).ToArray()),
                    Pick("X %","x:"+m.bone,m.x,offset),Pick("Y %","y:"+m.bone,m.y,offset),Pick("Z %","z:"+m.bone,m.z,offset),
                    Pick("Pitch","pitch:"+m.bone,m.pitch,angle),Pick("Yaw","yaw:"+m.bone,m.yaw,angle),Pick("Roll","roll:"+m.bone,m.roll,angle),
                    Pick("Size %","size:"+m.bone,m.size,new[]{25,50,75,100,125,150,200,250,300}),
                    Pick("Smoothing %","smooth:"+m.bone,m.smooth,new[]{0,25,50,75,90,99,100}),
                    Item("Remove","wear:drop:"+m.bone)}));
            }
            var advanced=new List<object>();
            advanced.Add(Item("Visible meshes",children:rig.Parts.Select((name,i)=>Item($"{i+1} · {name}","wear:mesh:"+i,!l.hidden.Contains(i),literal:true)).ToArray()));
            advanced.Add(Item("Material tint",children:rig.Materials.Select((name,i)=>Item($"{i+1} · {name}",literal:true,
                children:palette.Select((label,j)=>Item(label,$"wear:tint:{i}:{j}",(l.tint.TryGetValue(i,out var t)?t:0)==j)).ToArray())).ToArray()));
            items.Add(Item("Parts & colors",children:advanced));
            items.Add(Item("Outfits",children:Enumerable.Range(0,8).Select(i=>Item("#"+(i+1),children:new[]{
                Item("Save","wear:save:"+i),Item("Apply",w.slots[i]!=null?"wear:use:"+i:null)})).ToArray()));
            items.Add(Item("Content packs",children:packs));
            if(undo)items.Add(Item("Undo","wear:undo"));
            items.Add(Item("Reset outfit","wear:reset"));
            return Item("Wardrobe",children:pending?new[]{Item("Loading…")}:items.ToArray());
        }
    }
    public sealed partial class Companion
    {
        int wearTicket;
        bool wearBusy;
        Look undoLook;
        int[] undoChibiReturn;
        Wardrobe Closet=>Prefs.wardrobe;
        object ClosetMenu()=>!busy && slot.Current is IAvatarWardrobe rig?MenuModel.Closet(rig,Closet,wearBusy,undoLook!=null,PackMenu()):null;
        static Look CopyLook(Look src)=>JsonConvert.DeserializeObject<Look>(JsonConvert.SerializeObject(src));
        async void ChangeLook(string command)
        {
            if(busy || wearBusy || slot.Current is not IAvatarWardrobe rig)return;
            var w=Closet;
            int ticket=++wearTicket;
            wearBusy=true;
            try{
                string[] args=command.Split(new[]{':'},3);
                var l=CopyLook(w.current);
                var chibiReturn=w.chibiReturn;
                int Num()=>int.Parse(args[1]);
                switch(args[0]){
                    case "restore":break;
                    case "reset":l=new();chibiReturn=null;break;
                    case "undo":if(undoLook==null)return;l=CopyLook(undoLook);chibiReturn=undoChibiReturn;break;
                    case "save":w.slots[Num()]=l;Save();status="Saved outfit "+(Num()+1);return;
                    case "use":l=CopyLook(w.slots[Num()]??throw new InvalidDataException("Empty preset"));break;
                    case "chibi":
                        if(l.body==30 && l.head==270 && l.legs==60){
                            l.body=chibiReturn?[0]??100;l.head=chibiReturn?[1]??100;l.legs=chibiReturn?[2]??100;chibiReturn=null;
                        }else{
                            chibiReturn=new[]{l.body,l.head,l.legs};l.body=30;l.head=270;l.legs=60;
                        }
                        break;
                    case "normal":l.body=l.head=l.legs=100;chibiReturn=null;break;
                    case "body":l.body=Num();break;
                    case "head":l.head=Num();break;
                    case "legs":l.legs=Num();break;
                    case "fabric":l.fabric=Num();break;
                    case "mesh":if(!l.hidden.Remove(Num()))l.hidden.Add(Num());break;
                    case "tint":int color=int.Parse(args[2]);if(color==0)l.tint.Remove(Num());else l.tint[Num()]=color;break;
                    case "layer":l.AddPiece(command.Substring(6));break;
                    case "piece":l.SetPiece(Num(),l.pieces[Num()].group,!l.pieces[Num()].enabled);break;
                    case "group":l.SetPiece(Num(),int.Parse(args[2]),l.pieces[Num()].enabled);break;
                    case "cover":
                        string key=Look.PartKey(rig.Parts,int.Parse(args[2]));
                        var covers=l.pieces[Num()].covers;
                        if(!covers.Remove(key))covers.Add(key);
                        break;
                    case "removePiece":l.pieces.RemoveAt(Num());break;
                    case "garment":l.garment=command.Substring(8);break;
                    case "undress":l.garment=null;break;
                    case "add":l.Place(new Mount{bone=args[1],path=args[2],y=args[1]=="Head"?18:0,size=args[1]=="Head"?75:100});break;
                    default:
                        var m=l.mounts.Single(a=>a.bone==args[1]);
                        int Value()=>int.Parse(args[2]);
                        switch(args[0]){
                            case "move":l.mounts.Remove(m);m.bone=args[2];l.Place(m);break;
                            case "toggle":m.enabled=!m.enabled;break;
                            case "drop":l.mounts.Remove(m);break;
                            case "x":m.x=Value();break;
                            case "y":m.y=Value();break;
                            case "z":m.z=Value();break;
                            case "pitch":m.pitch=Value();break;
                            case "yaw":m.yaw=Value();break;
                            case "roll":m.roll=Value();break;
                            case "size":m.size=Value();break;
                            case "smooth":m.smooth=Value();break;
                            default:return;
                        }
                        break;
                }
                var applied=CopyLook(l);
                var scope=bindings;
                string identity=profile?.BindingKey;
                if(scope!=null && (applied.pieces.Any(p=>Managed(p.path)) || Managed(applied.garment) || applied.mounts.Any(m=>Managed(m.path)))){
                    await System.Threading.Tasks.Task.Run(()=>scope.ResolveOutfit(applied,identity));
                    if(!this || ticket!=wearTicket || slot.Current!=rig)return;
                }
                await rig.Wear(applied);
                if(!this || ticket!=wearTicket || slot.Current!=rig)return;
                if(trace && command.StartsWith("garment:"))Debug.Log("Wardrobe imported "+rig.Inspection());
                if(command!="restore"){
                    var prior=w.current;
                    var priorReturn=w.chibiReturn;
                    w.current=l;w.chibiReturn=chibiReturn;
                    if(!TrySave()){
                        w.current=prior;w.chibiReturn=priorReturn;
                        var previous=CopyLook(prior);
                        if(scope!=null)await System.Threading.Tasks.Task.Run(()=>scope.ResolveOutfit(previous,identity));
                        if(this && ticket==wearTicket && slot.Current==rig)await rig.Wear(previous);
                        return;
                    }
                    undoLook=prior;undoChibiReturn=priorReturn;status="Outfit applied";
                    if(args[0]=="chibi")Trigger("chibi");
                }
            }catch(Exception e){
                if(this && ticket==wearTicket){status="Wardrobe · "+e.Message;if(trace)Debug.Log("Wardrobe rejected "+e.GetType().Name);}
            }finally{
                if(this && ticket==wearTicket){wearBusy=false;Refresh();}
            }
        }
    }
}
