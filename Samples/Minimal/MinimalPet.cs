using UnityEngine;
using MoeMate;
using MoeMate.Flat;
using MoeMate.UnityHost;

public sealed class MinimalPet : MonoBehaviour
{
    AvatarHost actor;
    [RuntimeInitializeOnLoadMethod]
    static void Boot()=>new GameObject("Minimal Pet").AddComponent<MinimalPet>();
    async void Start(){
        actor=new AvatarHost(new FlatImporter(new ModelResources(Application.streamingAssetsPath)));
        await actor.SwitchAsync("Puff.moe2d");
        if(!this)return;
        var view=gameObject.AddComponent<RasterView>();
        view.Attach(actor);
        var check=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-checkFlat");
        if(check>=0){
            var folder=System.Environment.GetCommandLineArgs()[check+1];
            foreach(var state in new[]{"normal","blink","talk","sit","hop"}){
                if(state=="hop")actor.Current.Play("hop",0,false,0);
                for(int i=0;i<10;i++)actor.Current.ApplyFrame(new AvatarFrame{
                    Delta=.05f,Blink=state=="blink"?1:0,Mouth=state=="talk"?1:0,Sitting=state=="sit"});
                System.IO.File.WriteAllBytes(System.IO.Path.Combine(folder,state+".png"),view.Draw().EncodeToPNG());
            }
            Debug.Log("MoeMate raster frames ready");
            Application.Quit();
        }
    }
    void Update(){
        float t=Time.time;
        actor?.Current?.ApplyFrame(new AvatarFrame{Seconds=t,Delta=Time.deltaTime,GazeX=Mathf.Sin(t),
            Blink=t%4f<.12f?1:0,Mouth=Mathf.Max(0,Mathf.Sin(5*t))});
    }
    void OnDestroy()=>actor?.Dispose();
}
