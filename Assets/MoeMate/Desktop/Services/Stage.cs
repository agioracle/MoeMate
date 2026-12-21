using System.Collections;
using UnityEngine;

namespace MoeMate.Desktop
{
    public sealed partial class Companion
    {
        int stage;
        float backdrop;
        void SetStage(int mode)
        {
            if(stage==mode || (mode!=0 && (busy || slot.Current==null || Window.Hidden)))return;
            if(life.Busy)Choose(Prop.None);
            interacting=false;
            behavior.Wake();
            dragHold=0;
            stage=mode;
            Panels.Stage(mode);
            if(trace)Debug.Log($"Stage mode={mode} idle={Input.IdleSeconds:F1}");
            Refresh();
        }
        void UpdateStage()
        {
            if(stage==0 && settings.saver>0 && Input.IdleSeconds>=settings.saver &&
                !Input.Paused && !Input.Dragging && !life.Busy && ringing==Notice.None && !Input.Holding)
                SetStage(2);
            if(stage==0 && backdrop<=0)return;
            backdrop=Mathf.MoveTowards(backdrop,stage==0?0:1,Time.unscaledDeltaTime/.5f);
            GetComponent<Camera>().backgroundColor=Color.Lerp(Color.clear,new Color(.08f,.095f,.16f,1),Mathf.SmoothStep(0,1,backdrop));
        }
        IEnumerator TestInteraction()
        {
            SetStage(1);
            yield return new WaitForSecondsRealtime(1.5f);
            if(slot.Current.TryAnchor("head",out float x,out float y))host.CheckTap(x,y+.04f);
            yield return new WaitForSecondsRealtime(1);
            Debug.Log($"Tap released={!Input.Holding} flags={host.InputFlags}");
            Handle("timer:1");
            yield return new WaitForSecondsRealtime(2);
            Debug.Log($"Before dismiss={ringing}");
            host.CheckTap(.25f,.5f);
            yield return new WaitForSecondsRealtime(.6f);
            Debug.Log($"After dismiss={ringing}");
            SetStage(0);
            yield return new WaitForSecondsRealtime(1);
            Handle("lock");
            Handle("walkRight");
            yield return new WaitForSecondsRealtime(.5f);
            Debug.Log($"Locked={settings.locked} state={behavior.Current.State}");
            Handle("lock");
            Handle("interact");
            Choose(Prop.Cake);
            yield return new WaitForSecondsRealtime(.15f);
            Debug.Log($"Before switch flags={host.InputFlags} item={life.Item}");
            var other=settings.library.Find(p=>p!=profile && System.IO.File.Exists(p.path));
            if(other==null)yield break;
            Handle("select:"+other.id);
            while(busy || poolBusy)yield return null;
            yield return new WaitForSecondsRealtime(.5f);
            Debug.Log($"After switch changed={profile==other} flags={host.InputFlags} busy={life.Busy}");
        }
        IEnumerator TestStage()
        {
            foreach(int mode in new[]{1,0,2,0})
            {
                SetStage(mode);
                yield return new WaitForSecondsRealtime(2);
                Debug.Log($"Stage sample={stage} size={Screen.width}x{Screen.height} alpha={backdrop:F2}");
            }
        }
    }
}
