using UnityEngine;
namespace MoeMate.UnityHost {
    public interface IDesktopWindow {
        bool Ready{get;} bool NativeWindow{get;} bool Hidden{get;}
        bool StartWindow(int x,int y);float Walk(float pixels);void UpdateDepth(float depth);void Command(int command);
    }
    public interface IDesktopInput {
        Vector2 Cursor{get;} Vector2 Contact{get;}
        bool Dragging{get;} bool Sitting{get;} bool Holding{get;} bool Paused{get;} bool BrowsingPanel{get;}
        float Left{get;}float Right{get;}float DragX{get;}float DragY{get;}float IdleSeconds{get;}
    }
    // Optional input capability: UI can block touch while allowing dance playback.
    // Existing platform adapters retain their Paused fallback without API changes.
    public interface IDesktopInteractionInput { bool InteractionBlocked{get;} }
    public interface IDesktopNotifications {void Notice(string text,bool alert);void Message(string text,int speed);}
    public interface IDesktopPanels {
        bool Ready{get;}
        void Expressions(string json,bool refresh=false);void Studio(string json,bool refresh);void Character(string json,bool refresh=false);
        void Reminders(string json,int open);void Style(string json,int theme,bool large);bool Tuning(string json,bool open);void Stage(int mode);
    }
}
