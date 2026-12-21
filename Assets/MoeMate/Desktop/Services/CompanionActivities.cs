using System;
using UnityEngine;

namespace MoeMate.Desktop
{
    public sealed partial class Companion
    {
        CompanionLife life=new();
        PropView props;
        Gesture logged;
        Vector2 propCursor,launchPoint;
        float lastSave;
        // Isolated player check only. No OS events or global pointer movement.
        float replay=-1;
        System.Collections.IEnumerator VerifyActivities()
        {
            foreach(var item in new[]{Prop.Smoothie,Prop.Cake,Prop.Ball})
            {
                yield return new WaitForSecondsRealtime(1);
                replay=0;
                Choose(item);
                float start=Time.unscaledTime;
                while(life.Busy && Time.unscaledTime-start<5)
                {
                    replay=Time.unscaledTime-start;
                    yield return null;
                }
                replay=-1;
                Debug.Log($"Finished {item} busy={life.Busy} fullness={life.Fullness:F3}");
            }
            Handle("studio");
            if(CurrentPools.items.Count<2)yield break;
            // Exercise the same commands as the panel on the isolated QA library.
            int owner=revision;
            yield return new WaitForSecondsRealtime(.5f);
            if(owner!=revision)yield break;
            Handle("tune:0:150:250:0");
            while(poolBusy)yield return null;
            if(owner!=revision)yield break;
            Handle("preview:0");
            yield return new WaitForSecondsRealtime(2.5f);
            if(owner!=revision)yield break;
            Handle("arrange:0:2");
            while(poolBusy)yield return null;
            if(owner!=revision)yield break;
            var row=CurrentPools.items[1];
            Debug.Log($"Library speed={row.speed} fade={row.fade} loop={row.loop} preview={pools?.Previewing}");
            Handle("nextPose");
        }
        System.Collections.IEnumerator VerifyCustom()
        {
            var source=Argument("-prop")??Prefs.propPath;
            if(string.IsNullOrEmpty(source))yield break;
            var owner=Prefs;
            bool original=owner.propToy;
            foreach(bool toy in new[]{false,true})
            {
                if(owner!=Prefs)break;
                owner.propToy=toy;
                replay=0;
                if(!props.HasCustom)
                {
                    var load=LoadProp(System.IO.Path.GetFullPath(source));
                    while(!load.IsCompleted)yield return null;
                    if(load.IsFaulted)Debug.LogException(load.Exception);
                }
                else Choose(Prop.Custom);
                if(owner!=Prefs || life.Item!=Prop.Custom){replay=-1;break;}
                float start=Time.unscaledTime;
                while(life.Busy && Time.unscaledTime-start<5)
                {
                    replay=Time.unscaledTime-start;
                    yield return null;
                }
                replay=-1;
                Debug.Log($"Custom toy={toy} busy={life.Busy} bounces={life.Bounces} fullness={life.Fullness:F3}");
                yield return new WaitForSecondsRealtime(1);
            }
            owner.propToy=original;Save();
        }
        int propTicket;
        void ImportProp(string path)=>_=LoadProp(path);
        async System.Threading.Tasks.Task LoadProp(string path)
        {
            if(busy || slot.Current==null || string.IsNullOrEmpty(path))return;
            int ticket=++propTicket,owner=revision;
            status="Loading prop…";Refresh();
            try
            {
                var model=await UnityHost.AvatarFactory.LoadProp(path);
                if(!this || propTicket!=ticket || revision!=owner){Destroy(model);return;}
                if(life.Busy)Choose(Prop.None);
                props.Install(model);
                Prefs.propPath=path;
                Save();
                if(trace)Debug.Log("Custom GLB loaded");
                Choose(Prop.Custom);
            }
            catch(Exception e)
            {
                if(!this || ticket!=propTicket || owner!=revision)return;
                status=e is TimeoutException?Tr("Choose the GLB again with G"):"Prop import failed · "+e.Message;
                Debug.LogWarning(status);Refresh();
            }
        }
        void Choose(Prop item)
        {
            if(slot.Current==null || busy)return;
            if(item==Prop.Custom && !props.HasCustom)
            {
                if(string.IsNullOrEmpty(Prefs.propPath))Window.Command(12);
                else ImportProp(Prefs.propPath);
                return;
            }
            propTicket++;
            life.CustomToy=Prefs.propToy;
            if(item!=Prop.None && (behavior.Current.State==Activity.Sleep || behavior.Current.State==Activity.Walk))behavior.Wake();
            life.Select(item);
            if(trace)Debug.Log("Selected "+life.Item);
            Window.Command(life.Item==Prop.None?10:9);
            behavior.Attend();
            status=life.Item==Prop.None?"Put away":life.IsToy?"Touch the ball to bounce":"Bring food to the face";
            Refresh();
        }
        void SaveFullness()
        {
            if(profile==null)settings.demoFullness=life.Fullness;
            else profile.fullness=life.Fullness;
        }
        Reaction Activities(float dt,in Motion m,bool touching,ref Vector2 target)
        {
            var prior=life.Item;
            if(touching)behavior.Attend();
            bool occupied=touching || pools?.Previewing==true;
            var r=life.Tick(dt,m.State,occupied,Options.autonomous,temperament.Pace);
            var priorFeeling=temperament.Feeling;
            temperament.Tick(dt,m.State,occupied || life.Busy,DateTime.Now.Hour,ref r);
            if(temperament.Rest)behavior.Sleep();
            if(temperament.Rise)behavior.Wake();
            if(stage==0 && !settings.locked && temperament.SeekSeat && settings.edge!=0)
            {
                Window.Command(11);
                if(trace)Debug.Log("Seek nearby seat");
            }
            if(priorFeeling!=temperament.Feeling)
            {
                if(trace)Debug.Log($"Feeling {temperament.Feeling} personality={Prefs.personality} bond={Prefs.bond:F3}");
                Refresh();
            }
            if(trace && logged!=life.Action){logged=life.Action;Debug.Log($"Gesture {logged} at={Time.unscaledTime:F2}");}
            if(life.Item!=Prop.None)
            {
                slot.Current.TryAnchor("feed",out float x,out float y);
                var cursor=replay<0?Input.Cursor:Vector2.Lerp(new Vector2(.25f,.42f),
                    life.IsToy?new Vector2(.33f,.47f):new Vector2(x,y),Mathf.SmoothStep(0,1,replay/1.25f));
                float dx=(cursor.x-x)*2*Screen.width/Screen.height,dy=(cursor.y-y)*2;
                bool near=dx*dx+dy*dy<=.01f;
                bool ball=life.IsToy;
                if(life.Offer(ball?(Input.Holding || replay>1):near,cursor.x>.5f?-1:1))
                {
                    launchPoint=cursor;Trigger(ball?"toy":"food");
                    if(ball)Say("Catch!","接住！");else Say("That was delicious!","好好吃！");
                    temperament.Reward(false);SaveFullness();Save();
                    if(trace)Debug.Log($"Offer {life.Item} fullness={life.Fullness:F3} offset={dx:F3},{dy:F3}");
                }
                if(!ball && near && !life.Consumed && life.Fullness>=.98f && status!="Full · try again later")
                {
                    status="Full · try again later";Refresh();
                }
                propCursor=cursor;
                if(life.Consumed)
                {
                    // The straw, cake topping and centred GLB have different contact heights.
                    float drop=life.Item==Prop.Smoothie?.094f:life.Item==Prop.Cake?.075f:.053f;
                    propCursor=Vector2.Lerp(launchPoint,new Vector2(x,y-drop),Mathf.SmoothStep(0,1,life.BiteProgress));
                }
                if(life.Bounces>0)propCursor=launchPoint+new Vector2(life.BallX,life.BallHeight);
                propCursor.x=Mathf.Clamp(propCursor.x,.1f,.9f);
                propCursor.y=Mathf.Clamp(propCursor.y,.09f,.88f);
                target=Vector2.ClampMagnitude(propCursor-new Vector2(x,y),.75f);
                if(life.Bounces>0)
                {
                    r.Reaching=true;r.ToyX=propCursor.x;r.ToyY=propCursor.y;
                }
                behavior.Attend();
            }
            else if(prior!=Prop.None)
            {
                Window.Command(10);
                status=life.Consumed?"Enjoyed a snack":"Ready";
                Refresh();
            }
            else if(life.Action!=Gesture.None)
                target=Vector2.Lerp(target,new Vector2(-r.Scan,.14f*r.Stretch),Mathf.Max(Mathf.Abs(r.Scan),Mathf.Max(r.Yawn,r.Stretch)));
            props.Draw(life,propCursor,dt);
            if(Time.unscaledTime-lastSave>30)
            {
                lastSave=Time.unscaledTime;
                float before=profile?.fullness??settings.demoFullness;
                if(before!=life.Fullness){SaveFullness();Save();Refresh();}
            }
            return r;
        }
    }
}
