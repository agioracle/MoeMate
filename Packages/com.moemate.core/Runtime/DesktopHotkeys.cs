using System.Collections.Generic;
using System.Collections.ObjectModel;
namespace MoeMate {
    public static class DesktopHotkeys {
        public static readonly IReadOnlyDictionary<string,string> Bindings=new ReadOnlyDictionary<string,string>(new Dictionary<string,string>{
            ["l"]="chat",["q"]="wheel",["u"]="tuning",["m"]="menu",["v"]="stage",["j"]="portrait",["r"]="reminders",["g"]="glbPicker",["t"]="useCustom",["k"]="character",
            ["f"]="prop:Smoothie",["c"]="prop:Cake",["b"]="prop:Ball",["p"]="studio",["i"]="interact",["e"]="editor",["a"]="walkLeft",["d"]="walkRight",["s"]="sleep",["w"]="wake",["n"]="nextPose",["h"]="smile"
        });
        public static bool TryResolve(char key,out string action)=>Bindings.TryGetValue(char.ToLowerInvariant(key).ToString(),out action);
    }
}
