using System;
namespace MoeMate.Desktop {
    public static class WindowsEntryPoints {
        // Native-only surfaces must be visibly unavailable rather than silently ignored.
        public static bool Supported(string action){
            if(!ActionRequest.TryParse(action,out var a))return false;
            if(DesktopFileRequest.TryCreate(action,out _))return true;
            switch(a.Id){
                case "tour":case "appearance":case "resetSettings":case "guide":case "studio":case "editor":case "tuning":case "countdown":case "reminders":case "catalog":case "pack":case "importSettings":case "fold":case "hide":case "reset":case "edge":case "anchor":case "height":case "depth":case "nearby":case "compact":case "stage":case "wall":case "interact":case "screensaver":case "saver":case "monitor":return false;
                case "light":return !a.Argument.StartsWith("ambient",StringComparison.Ordinal);
                default:return true;
            }
        }
    }
}
