using System;
using System.Linq;
using System.Collections.Generic;
using Newtonsoft.Json;
using UnityEngine;

namespace MoeMate.Desktop
{
    static partial class MenuModel
    {
        static object RigMenu(RigResponse rig,AvatarInfo info){
            object Degrees(string label,string field,int selected,params int[] steps)=>
                Item(label,children:steps.Select(degrees=>Item(degrees+"°","rig:"+field+":"+degrees,selected==degrees)).ToArray());
            var rows=new List<object>{
                Degrees("Head yaw","yaw",rig.headYaw,0,15,30,45,60,75,90),
                Degrees("Head pitch","pitch",rig.headPitch,0,10,20,30,45,60),
                Degrees("Eyes","eyes",rig.eyes,0,6,12,18,24),
                Degrees("Spine","spine",rig.spine,0,5,10,15,20,30),
                Item("Plant feet","rig:ground",rig.ground),
                Item("Hold hands","rig:hands",rig.hands)
            };
            if(info?.Channels!=null){
                var choices=info.Channels.Where(c=>c.Kind==ChannelKind.Expression).ToArray();
                if(choices.Length!=0)for(int i=0;i<RigResponse.Roles.Length;i++){
                    var key=RigResponse.Roles[i];
                    rig.face.TryGetValue(key,out var chosen);
                    var actions=new List<object>{Item("Original","rig:map:"+i,chosen==null)};
                    foreach(var channel in choices)
                        actions.Add(Item(channel.Id,"rig:map:"+i+":"+channel.Id,chosen==channel.Id,literal:true));
                    rows.Add(Item(i==3?"Calm":key,children:actions));
                }
            }
            rows.Add(Item("Reset","rig:reset"));
            return Item("Rig response",children:rows);
        }
    }

    public sealed partial class Companion
    {
        float rigPreviewUntil;
        int previewRole=-1;
        void EditRig(string command){
            if(busy || slot.Current==null)return;
            var parts=command.Split(new[]{':'},3);
            var prior=Prefs.rig;
            var next=JsonConvert.DeserializeObject<RigResponse>(JsonConvert.SerializeObject(prior));
            int preview=-1;
            int value=0;
            if(parts.Length>1 && !int.TryParse(parts[1],out value))return;
            switch(parts[0]){
                case "reset":next=new RigResponse();break;
                case "yaw":next.headYaw=value;break;
                case "pitch":next.headPitch=value;break;
                case "eyes":next.eyes=value;break;
                case "spine":next.spine=value;break;
                case "hands":next.hands=!next.hands;break;
                case "ground":next.ground=!next.ground;break;
                case "map":
                    if(parts.Length<2 || value<0 || value>=RigResponse.Roles.Length)return;
                    string key=RigResponse.Roles[value];
                    if(parts.Length==2)next.face.Remove(key);
                    else if(slot.Current.Info.Channels.Any(c=>c.Kind==ChannelKind.Expression && c.Id==parts[2]))
                        next.face[key]=parts[2];
                    else return;
                    preview=value;break;
                default:return;
            }
            next.Normalize();Prefs.rig=next;
            if(!TrySave()){Prefs.rig=prior;Refresh();return;}
            previewRole=preview;rigPreviewUntil=Time.unscaledTime+1.4f;
            Refresh();
        }
        void PreviewRig(ref AvatarFrame frame){
            if(previewRole<0)return;
            float remaining=rigPreviewUntil-Time.unscaledTime;
            if(remaining<=0 || frame.Motion.State!=Activity.Idle || frame.Touching || frame.Dragging || life.Busy){
                previewRole=-1;return;
            }
            frame.PreviewRole=previewRole+1;
            frame.PreviewWeight=Mathf.SmoothStep(0,1,Mathf.Min(remaining,1.4f-remaining)*4);
        }
    }
}
