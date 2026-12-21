using System;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
namespace MoeMate.Desktop
{
    public sealed partial class Companion
    {
        AudioSource mediaSource;
        string mediaPath;
        int mediaTicket;
        MediaFiles.Source mediaInput;
        void MediaDeviceChanged(bool changed){
            if(mediaSource)mediaSource.Stop();
            // Aggregate audio taps can themselves raise Unity device notifications.
            // Let the platform compare endpoint identities before restarting capture.
            // A notification for the same device must not reset the beat history.
            if(windowSlot==0 && senseFlags!=0){devicePoll=0;retries=0;}
            if(trace)Debug.Log("DanceMedia device changed="+changed);
        }
        void StopMedia(){
            mediaTicket++;mediaPath=null;
            mediaCancellation?.Cancel();mediaCancellation?.Dispose();mediaCancellation=null;
            mediaRequest?.Abort();mediaRequest=null;
            if(mediaSource){mediaSource.Stop();if(mediaSource.clip)Destroy(mediaSource.clip);Destroy(mediaSource);mediaSource=null;}
            mediaInput?.Dispose();mediaInput=null;
        }
        System.Threading.CancellationTokenSource mediaCancellation;
        UnityEngine.Networking.UnityWebRequest mediaRequest;
        void ReadMedia(string path,int ticket){StartCoroutine(LoadMedia(path,ticket));}
        System.Collections.IEnumerator LoadMedia(string path,int ticket){
            var cancel=mediaCancellation=new System.Threading.CancellationTokenSource();
            string cache=Path.Combine(Application.temporaryCachePath,"DanceMedia");
            var task=Task.Run(()=>MediaFiles.Prepare(path,cache,cancel.Token));
            while(!task.IsCompleted)yield return null;
            if(task.IsCanceled || task.IsFaulted){
                if(task.IsFaulted && ticket==mediaTicket){status="Audio unavailable · "+task.Exception.GetBaseException().Message;Refresh();}
                yield break;
            }
            var input=task.Result;
            {
                if(!this || ticket!=mediaTicket){input.Dispose();yield break;}
                mediaInput=input;
                using(var request=UnityEngine.Networking.UnityWebRequestMultimedia.GetAudioClip(new Uri(input.Path).AbsoluteUri,input.Type)){
                    mediaRequest=request;request.timeout=30;
                    ((UnityEngine.Networking.DownloadHandlerAudioClip)request.downloadHandler).streamAudio=true;
                    yield return request.SendWebRequest();
                    if(mediaRequest==request)mediaRequest=null;
                    if(!this || ticket!=mediaTicket)yield break;
                    if(request.result!=UnityEngine.Networking.UnityWebRequest.Result.Success){status="Audio unavailable · "+request.error;Refresh();yield break;}
                    var clip=UnityEngine.Networking.DownloadHandlerAudioClip.GetContent(request);
                    mediaSource=gameObject.AddComponent<AudioSource>();mediaSource.playOnAwake=false;
                    mediaSource.spatialBlend=0;mediaSource.loop=true;mediaSource.clip=clip;
                    if(trace)Debug.Log("DanceMedia ready samples="+clip.samples+" format="+Path.GetExtension(path));
                }
            }
        }
        void ChangeMedia(string arg){
            if(following)return;
            int split=arg.IndexOf(':');
            if(split<0 || !int.TryParse(arg.Substring(0,split),out int index) || index<0 || index>=CurrentPools.items.Count)return;
            var row=CurrentPools.items[index];
            if(row.group!=Activity.Dance)return;
            string path=arg.Substring(split+1);
            if(path.Length>0 && (!MediaFiles.Supported(path) || !Path.IsPathRooted(path) || !File.Exists(path))){status="Choose a local audio file";Refresh();return;}
            row.media=path.Length==0?null:path;
            Save();Studio(true);Refresh();
            if(trace)Debug.Log("DanceMedia assigned="+(row.media==null?"none":Path.GetExtension(path)));
        }
        void UpdateMedia(bool paused){
            string desired=windowSlot==0 && !following && dance.Playing && pools?.UsingDance==true?pools.DanceMedia:null;
            if(desired!=mediaPath){StopMedia();mediaPath=desired;if(desired!=null)ReadMedia(desired,mediaTicket);}
            if(!mediaSource || !mediaSource.clip)return;
            var source=mediaSource;
            source.volume=settings.feedback.effect;
            source.pitch=pools.Rate;
            float position=pools.ClipTime%source.clip.length;
            float error=Mathf.Abs(source.time-position);
            error=Mathf.Min(error,source.clip.length-error);
            if(error>.05f || !source.isPlaying && !paused)source.time=position;
            if(paused)source.Pause();else if(!source.isPlaying)source.Play();
        }
    }
}
