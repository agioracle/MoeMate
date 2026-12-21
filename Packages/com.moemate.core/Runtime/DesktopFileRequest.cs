using System;
namespace MoeMate {
    public readonly struct DesktopFileRequest {
        public readonly string Action,Filter,Prefix;
        public readonly bool Directory;
        DesktopFileRequest(string action,string filter,string prefix,bool directory=false){Action=action;Filter=filter;Prefix=prefix;Directory=directory;}
        public static bool TryCreate(string action,out DesktopFileRequest request){
            request=default;
            if(!ActionRequest.TryParse(action,out var cmd))return false;
            string arg=cmd.Argument;
            if(arg.Length>128)return false;
            string filter="Characters\0*.vrm;*.moe2d;*.model3.json\0\0",prefix;
            switch(cmd.Id){
                case "import":case "pick":if(arg.Length!=0)return false;prefix="inspectModel:";break;
                case "pickGlb":if(arg.Length!=0)return false;filter="GLB\0*.glb\0\0";prefix="glb:";break;
                case "vrma":if(!Enum.TryParse(arg,out Activity group) || !Enum.IsDefined(typeof(Activity),group))return false;filter="VRMA\0*.vrma\0\0";prefix="motion:"+arg+":";break;
                case "media":if(!int.TryParse(arg,out int index) || index<0 || index>10000)return false;filter="Audio\0*.wav;*.mp3;*.ogg;*.aif;*.aiff;*.m4a;*.aac;*.flac\0\0";prefix="media:"+index+":";break;
                case "locate":case "replace":if(arg.Length!=64 || !Array.TrueForAll(arg.ToCharArray(),Uri.IsHexDigit))return false;prefix=(cmd.Id=="replace"?"inspectUpdate:":"locate:")+arg+":";break;
                case "wearFile":if(arg.Length==0)return false;filter="GLB\0*.glb\0\0";prefix="wear:"+arg;break;
                case "scanDance":case "pickVoice":if(arg.Length!=0)return false;request=new DesktopFileRequest(action,"",cmd.Id=="scanDance"?"danceFolder:":"voiceFolder:",true);return true;
                default:return false;
            }
            request=new DesktopFileRequest(action,filter,prefix);return true;
        }
    }
}
