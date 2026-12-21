using System.Collections;
using UnityEngine;

namespace MoeMate.Desktop
{
    public sealed partial class Companion
    {
        IEnumerator TestRecital()
        {
            settings.dialogue=new DialogueOptions{voice=1,language="en",volume=0};
            const string line="Thank you, I am happy to see you! Are you ready to go outside? I am sorry I was late.";
            ThreadLog.Lines.Add("Shall we go for a walk?");
            ThreadLog.Lines.Add(line);
            Panel(true);StartCoroutine(Illustrate());
            yield return new WaitForSecondsRealtime(.6f);
            var task=RunDialogue(line,false);
            while(!task.IsCompleted)yield return null;
            var probe=slot.Current as IAvatarMouthProbe;
            float mesh=0,smile=0,wonder=0,concern=0,nod=0;
            int frames=0,quiet=0;
            while(reader.isPlaying){
                frames++;
                float current=probe?.ShapeWeight()??-1;
                mesh=Mathf.Max(mesh,current);
                if(opening<.01f && current<1)quiet++;
                smile=Mathf.Max(smile,performance.Smile);wonder=Mathf.Max(wonder,performance.Wonder);
                concern=Mathf.Max(concern,performance.Concern);nod=Mathf.Max(nod,Mathf.Abs(performance.Nod));
                if(frames%6==0)Debug.Log($"Delivery t={reader.time:F3} mesh={current:F2} smile={performance.Smile:F2} wonder={performance.Wonder:F2} concern={performance.Concern:F2} nod={performance.Nod:F2}");
                yield return null;
            }
            yield return new WaitForSecondsRealtime(.5f);
            bool ok=frames>20 && mesh>1 && quiet>0 && smile>.3f && wonder>.2f && concern>.25f && nod>1 && opening==0 && performance.Nod==0;
            Debug.Log($"Recital ok={ok} frames={frames} mesh={mesh:F1} quiet={quiet} end={probe?.ShapeWeight():F1} nod={nod:F2} status={message}");
            BeginDelivery("谢谢你！要出发吗？",null);
            yield return new WaitForSecondsRealtime(.35f);
            bool silent=performance.Smile>.2f && opening==0 && !reader.isPlaying;
            StopDialogue();
            bool reset=performance.Smile==0 && delivery==null;
            var replayTask=RunDialogue(line,false);
            while(!replayTask.IsCompleted)yield return null;
            yield return new WaitForSecondsRealtime(.4f);
            DialoguePreferences(2);
            yield return new WaitForSecondsRealtime(.4f);
            bool playing=reader.isPlaying && reader.time>.5f;
            Debug.Log($"Recital preferencesPlaying={playing}");
            DialogCommand("{\"action\":\"stop\"}");
            yield return new WaitForSecondsRealtime(.3f);
            bool stopped=playing && !reader.isPlaying && opening==0 && performance.Nod==0 && sample==null;
            Debug.Log($"Recital silent={silent} released={reset} interrupted={stopped}");
            Application.Quit(ok && silent && reset && stopped?0:5);
        }
        IEnumerator TestDialogue()
        {
            settings.dialogue=new DialogueOptions{url="http://127.0.0.1:18764/v1/chat/completions",model="default_model",
                language=Argument("-dialogLanguage")=="zh"?"zh":"en",output=60,voice=1,autoSpeak=true,volume=.65f};
            Prefs.persona=Chat.language=="zh"?"请用中文简短回答。":"Answer briefly in English.";
            Panel(true);
            var probeMouth=slot.Current as IAvatarMouthProbe;
            float baseline=probeMouth?.ShapeWeight()??-1;
            var task=RunDialogue(Chat.language=="zh"?"请重复这句话，你好，很高兴见到你。":"Say exactly: Hello there, it is wonderful to meet you today.",true);
            while(!task.IsCompleted)yield return null;
            float peak=0,shape=-1,maxRound=0,maxWide=0;
            int frames=0,position=0;
            while(reader.isPlaying){
                maxRound=Mathf.Max(maxRound,round);maxWide=Mathf.Max(maxWide,wide);
                peak=Mathf.Max(peak,opening);shape=Mathf.Max(shape,probeMouth?.ShapeWeight()??-1);
                frames++;position=reader.timeSamples;
                yield return null;
            }
            yield return null;
            Debug.Log($"P6 turns={ThreadLog.Lines.Count} speechFrames={frames} position={position} mouth={peak:F3} wide={maxWide:F2} round={maxRound:F2} mesh={baseline:F2}->{shape:F2}->{probeMouth?.ShapeWeight():F2} state={message}");
            DialogCommand("{\"action\":\"replay\"}");
            while(request!=null)yield return null;
            yield return new WaitForSecondsRealtime(.25f);
            bool replay=reader.isPlaying;
            if(Argument("-checks")==null || settings.library.Count<2){
                StopDialogue();Panel(false,"");Debug.Log($"P6 replay={replay} stopped={!reader.isPlaying}");yield break;
            }
            Chat.url="http://127.0.0.1:18765/slow";Chat.autoSpeak=false;
            var stale=RunDialogue("test",true);
            Debug.Log($"P6 replay={replay} interrupted={!reader.isPlaying}");
            yield return new WaitForSecondsRealtime(.2f);
            Chat.protocol=1;Chat.url="http://127.0.0.1:18765/v1/messages";credential="QA_PRIVATE_KEY";
            Chat.voice=2;Chat.autoSpeak=true;Chat.voiceUrl="http://127.0.0.1:18765/tts";
            Chat.authorized=true;Chat.reference="QA_ONLY";
            task=RunDialogue("QA_PRIVATE_INPUT",true);
            while(!task.IsCompleted)yield return null;
            Debug.Log($"P6 mock turns={ThreadLog.Lines.Count} tts={reader.isPlaying} volume={reader.volume} state={message}");
            Chat.voiceUrl="http://127.0.0.1:18765/malformed";
            task=RunDialogue("QA_PRIVATE_INPUT",true);
            while(!task.IsCompleted)yield return null;
            Debug.Log($"P6 ttsFailure retained={ThreadLog.Lines.Count} state={message}");
            Chat.autoSpeak=false;timeoutMs=650;
            foreach(string path in new[]{"18765/slow","18765/limit","18765/malformed","18765/redirect","18766/offline"}){
                Chat.url="http://127.0.0.1:"+path;
                task=RunDialogue("test",true);
                while(!task.IsCompleted)yield return null;
                Debug.Log($"P6 {path} retained={ThreadLog.Lines.Count} state={message}");
            }
            DialogCommand("{\"action\":\"clear\"}");
            Debug.Log($"P6 cleared={ThreadLog.Lines.Count} stale={stale.IsCompleted}");
            Chat.discord=Chat.minecraft=true;Chat.client="999999999999999999";
            links.Configure(Chat,true);
            yield return new WaitForSecondsRealtime(4);
            Debug.Log("P6 links "+links.Status);
            links.Dispose();
            Chat.discord=Chat.minecraft=false;
            Chat.url="http://127.0.0.1:18765/slow";timeoutMs=5000;
            _=RunDialogue("test",true);
            yield return new WaitForSecondsRealtime(.2f);
            settings.dialogue=new DialogueOptions();credential="";
            Load(settings.library[1].path);
            while(busy)yield return null;
            yield return new WaitForSecondsRealtime(2);
            Debug.Log($"P6 switch isolated={ThreadLog.Lines.Count==0 && request==null && !reader.isPlaying && string.IsNullOrEmpty(Prefs.persona)}");
        }
    }
}
