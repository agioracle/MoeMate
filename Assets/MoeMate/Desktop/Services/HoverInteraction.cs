using System.Linq;
using UnityEngine;

namespace MoeMate.Desktop
{
    static partial class MenuModel
    {
        static object HoverMenu(CharacterPreferences prefs,AvatarInfo info){
            bool head=(info.Interactions&InteractionFeature.HeadPat)!=0;
            bool hands=(info.Interactions&InteractionFeature.Hands)!=0;
            return Item("Hover interaction",children:new[]{
                Item("Hover near head",head?"hover:head":null,head && prefs.hover.head),
                Item("Reach for pointer",hands?"hover:hands":null,hands && prefs.hover.hands),
                Item("Hover delay",children:new[]{.4f,.7f,1.2f,2f}.Select(v=>Item(v+" s","hover:delay:"+Mathf.RoundToInt(v*1000),Mathf.Abs(prefs.hover.delay-v)<.01f)).ToArray()),
                Item("Move away before repeating"),
                Item("Menus and dragging take priority")
            });
        }
        static object AdaptationMenu(AvatarInfo info){
            object Status(string label,InteractionFeature capability)=>Item(label,children:new[]{
                Item((info.Interactions&capability)!=0?"Available":"Unavailable")});
            var rows=new System.Collections.Generic.List<object>{
                Status("Head tracking",InteractionFeature.HeadGaze),Status("Eye tracking",InteractionFeature.EyeGaze),
                Status("Body tracking",InteractionFeature.TorsoGaze),Status("Head touch",InteractionFeature.HeadPat),
                Status("Hand interaction",InteractionFeature.Hands),Status("Chibi proportions",InteractionFeature.Proportions)
            };
            foreach(var warning in info.Warnings)rows.Add(Item(warning));
            return Item("Model adaptation",children:rows);
        }
    }

    public sealed partial class Companion
    {
        readonly HoverResponse hover=new();
        string lastHoverCandidate;
        bool lastHoverAllowed;
        void EditHover(string command){
            if(busy || slot.Current==null)return;
            var p=command.Split(':');var options=Prefs.hover;
            if(p[0]=="head")options.head=!options.head;
            else if(p[0]=="hands")options.hands=!options.hands;
            else if(p[0]=="delay" && p.Length==2 && int.TryParse(p[1],out int ms))options.delay=ms/1000f;
            else return;
            options.Normalize();hover.Reset();Save();Refresh();
        }
        string HoverTick(float dt,bool allowed,Vector2 cursor){
            string region=null;
            if(allowed && slot.Current.HitTest(cursor.x,cursor.y,out var hit)){
                var caps=slot.Current.Info.Interactions;
                if((hit=="head" || hit=="face") && (caps&InteractionFeature.HeadPat)!=0)region="head";
                if((hit=="left" || hit=="right") && Prefs.rig.hands && (caps&InteractionFeature.Hands)!=0)region=hit;
            }
            if(trace && (lastHoverCandidate!=region || lastHoverAllowed!=allowed)){
                Debug.Log($"Hover candidate={region??"none"} allowed={allowed} paused={Input.Paused} cursor={cursor}");
                lastHoverCandidate=region;lastHoverAllowed=allowed;
            }
            return hover.Update(dt,region,Prefs.hover,allowed);
        }
    }
}
