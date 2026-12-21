#import <Cocoa/Cocoa.h>
#import <QuartzCore/QuartzCore.h>
#import <ServiceManagement/ServiceManagement.h>
#import <UniformTypeIdentifiers/UniformTypeIdentifiers.h>

static NSWindow *pet;
static NSStatusItem *tray;
static NSMutableArray<NSString *> *events;
static NSMenu *menu;
static NSPoint start, origin;
static int eventSounds;
static BOOL dragging, hit, hidden, top, pass, modal, snapped;
static BOOL menuVisible(void);
static NSInteger edge;
static CGWindowID host;
static CGFloat ratio;
static id keyMonitor;
static NSString *result;
static NSArray<NSString *> *blocked;
static BOOL suppressed;
static NSString *revealException;
static void revealPet(BOOL home);
static void syncTabVisibility(void);
@class GardenItem;
static GardenItem *appRule;
static BOOL locked,hasMask;
static NSInteger stageMode;
static BOOL interacting,holding,usingProp;
static NSPoint contact,holdPoint;
static double touchUntil;
static void frontApp(NSString *identifier) {
    if(![revealException isEqual:identifier])revealException=nil;
    BOOL hide=!revealException && identifier && [blocked containsObject:identifier];
    if(hide!=suppressed) {
        suppressed=hide;syncTabVisibility();
        if(hide) [pet orderOut:nil];
        else if(!hidden) [pet orderFrontRegardless];
    }
}
static void queue(NSString *value) { if(value) [events addObject:value]; }
static void mainCall(dispatch_block_t block) {
    if(NSThread.isMainThread) block(); else dispatch_sync(dispatch_get_main_queue(),block);
}
#include "Sense.h"
#include "Local.h"
#include "SystemTools.h"
#include "Library.h"
#include "ExpressionPanel.h"
static CGFloat limit(CGFloat x,CGFloat a,CGFloat b) { return MAX(a,MIN(x,b)); }
static NSRect safeFrame(NSRect r) {
    NSScreen *target=NSScreen.screens.firstObject;
    CGFloat best=0;
    for(NSScreen *screen in NSScreen.screens) {
        NSRect overlap=NSIntersectionRect(screen.frame,r);
        CGFloat area=overlap.size.width*overlap.size.height;
        if(area>best) {target=screen; best=area;}
    }
    NSRect v=target.visibleFrame;
    r.origin.x=limit(r.origin.x,NSMinX(v),NSMaxX(v)-r.size.width);
    r.origin.y=limit(r.origin.y,NSMinY(v),NSMaxY(v)-r.size.height);
    return r;
}
static void move(NSPoint p) {
    NSRect r=pet.frame; r.origin=p;
    NSPoint destination=safeFrame(r).origin;
    if(!NSEqualPoints(pet.frame.origin,destination)) [pet setFrameOrigin:destination];
}
static void remember(void) {
    NSRect r=pet.frame;
    queue([NSString stringWithFormat:@"pos:%d,%d",(int)r.origin.x,(int)r.origin.y]);
}
static void detach(void);
static void resetPosition(void) {
    detach(); hidden=NO;
    NSRect v=NSScreen.screens.firstObject.visibleFrame;
    move(NSMakePoint(NSMaxX(v)-pet.frame.size.width-18,NSMinY(v)+6));
    [pet orderFrontRegardless];
    remember();
}
static void transparency(NSView *v) {
    if(v.layer) {
        if(v.layer.opaque)v.layer.opaque=NO;
        if(v.layer.backgroundColor && CGColorGetAlpha(v.layer.backgroundColor)!=0)
            v.layer.backgroundColor=NSColor.clearColor.CGColor;
    }
    for(NSView *child in v.subviews) transparency(child);
}
// WindowServer rectangles are in desktop points, Y down from display zero.
// Clip rectangles exposed to the renderer are normalized, Y up from the pet.
enum { MaxFront=12 };
static NSRect clips[MaxFront+1];
static NSInteger clipCount, seatedEdge;
static CGFloat hostFraction, lastRelease=-1;
static BOOL moved;
static CGFloat dragX,dragY,walkFraction;
static BOOL wasWalking;
static void endWalk(void) {
    if(wasWalking)remember();
    wasWalking=NO; walkFraction=0;
}
#include "Stage.h"
// Distances supplied by the rig are pixels, AppKit uses display points.
float MMWalk(float pixels) {
    __block float actual=0;
    mainCall(^{
        if(stageMode || locked || pixels==0 || dragging || snapped || modal || menuVisible() || hidden || suppressed) {endWalk();return;}
        CGFloat scale=MAX(1,pet.backingScaleFactor);
        NSPoint from=pet.frame.origin;
        CGFloat step=pixels+walkFraction;
        CGFloat rounded=round(step);
        walkFraction=step-rounded;
        wasWalking=YES;
        if(rounded!=0) {
            move(NSMakePoint(from.x+rounded/scale,from.y));
            actual=(pet.frame.origin.x-from.x)*scale;
            walkFraction+=rounded-actual;
            if(fabs(walkFraction)>2)endWalk();
        }
    });
    return actual;
}
static void detach(void) { snapped=NO; host=0; clipCount=0; seatedEdge=0; }
static void followFrames(BOOL acquire,NSArray *windows) {
    if(stageMode || locked || !edge || dragging || hidden || (!acquire && !host)) return;
    NSRect r=pet.frame, target=NSZeroRect;
    CGFloat screenTop=NSMaxY(NSScreen.screens.firstObject.frame);
    CGFloat scale=MAX(1,pet.backingScaleFactor);
    CGFloat distance=acquire?130/scale:CGFLOAT_MAX;
    CGWindowID found=0;
    NSInteger selected=0, index=0;
    NSMutableArray<NSValue *> *stack=[NSMutableArray array];
    for(NSDictionary *w in windows) {
        if([w[(id)kCGWindowOwnerPID] intValue]==getpid() || [w[(id)kCGWindowLayer] intValue]!=0) continue;
        if(w[(id)kCGWindowAlpha] && [w[(id)kCGWindowAlpha] floatValue]<.01)continue;
        CGRect frame;
        if(!CGRectMakeWithDictionaryRepresentation((__bridge CFDictionaryRef)w[(id)kCGWindowBounds],&frame)) continue;
        frame.origin.y=screenTop-CGRectGetMaxY(frame);
        CGWindowID wid=[w[(id)kCGWindowNumber] unsignedIntValue];
        CGFloat x=acquire?NSMidX(r):NSMinX(frame)+NSWidth(frame)*hostFraction;
        if(frame.size.width>100 && frame.size.height>60 && (acquire || wid==host) &&
            x>=NSMinX(frame) && x<=NSMaxX(frame)) {
            for(int i=1;i<=2;i++) {
                if((edge!=3 && edge!=i) || (!acquire && i!=seatedEdge)) continue;
                CGFloat y=i==1?NSMaxY(frame):NSMinY(frame);
                CGFloat d=fabs(NSMinY(r)+r.size.height*ratio-y);
                if(d>=distance) continue;
                BOOL covered=NO;
                if(acquire) for(NSValue *v in stack)
                    if(NSPointInRect(NSMakePoint(x,y),v.rectValue)) {covered=YES;break;}
                if(covered) continue;
                NSRect proposed=r;
                proposed.origin=NSMakePoint(x-NSWidth(r)/2,y-ratio*NSHeight(r));
                if(fabs(safeFrame(proposed).origin.y-proposed.origin.y)>2) continue;
                distance=d; found=wid; selected=i; target=frame; index=stack.count;
            }
        }
        if(!acquire && wid==host)break;
        [stack addObject:[NSValue valueWithRect:frame]];
    }
    if(!found) {detach();return;}
    if(acquire) hostFraction=(NSMidX(r)-NSMinX(target))/MAX(1,NSWidth(target));
    host=found; snapped=YES; seatedEdge=selected;
    CGFloat line=selected==1?NSMaxY(target):NSMinY(target);
    move(NSMakePoint(NSMinX(target)+NSWidth(target)*hostFraction-NSWidth(r)/2,line-NSHeight(r)*ratio));
    r=pet.frame;
    if(NSMidX(r)<NSMinX(target) || NSMidX(r)>NSMaxX(target)) {detach();return;}
    clips[0]=NSIntersectionRect(r,NSMakeRect(selected==1?NSMinX(target):NSMinX(r),
        NSMinY(r),selected==1?NSWidth(target):NSWidth(r),MAX(0,line-NSMinY(r))));
    clipCount=1;
    for(int i=0;i<index && clipCount<=MaxFront;i++) {
        NSRect intersection=NSIntersectionRect(r,stack[i].rectValue);
        if(!NSIsEmptyRect(intersection)) clips[clipCount++]=intersection;
    }
}
static void follow(BOOL acquire) {
    if(!edge || dragging || hidden || suppressed || (!acquire && !host)) return;
    followFrames(acquire,CFBridgingRelease(CGWindowListCopyWindowInfo(kCGWindowListOptionOnScreenOnly|kCGWindowListExcludeDesktopElements,kCGNullWindowID)));
}
@interface GardenItem : NSMenuItem
@property(nonatomic,copy) NSString *section;
@property(nonatomic) BOOL expand,literal;
@end
@implementation GardenItem
@end
@interface OrbitView : NSView <NSMenuDelegate>
@end
static OrbitView *drop;
static void showWheel(void);
@implementation OrbitView
-(void)openGarden:(id)sender {if(hidden || suppressed)revealPet(NO);else showWheel();}
-(void)menuWillOpen:(NSMenu *)sender {
    if(sender!=menu) return;
    modal=YES;
    NSRunningApplication *app=NSWorkspace.sharedWorkspace.frontmostApplication;
    appRule.hidden=!app.bundleIdentifier || app.processIdentifier==getpid();
    if(!appRule.hidden) {
        appRule.title=[NSString stringWithFormat:@"%@ · %@",tr(@"Hide while using this app"),app.localizedName?:app.bundleIdentifier];
        appRule.representedObject=[@"rule:" stringByAppendingString:app.bundleIdentifier];
        appRule.state=[blocked containsObject:app.bundleIdentifier]?1:0;
    }
}
-(void)menuDidClose:(NSMenu *)sender { if(sender==menu) modal=NO; }
-(NSView *)hitTest:(NSPoint)p { return nil; }
-(NSDragOperation)draggingEntered:(id<NSDraggingInfo>)sender { return NSDragOperationCopy; }
-(BOOL)performDragOperation:(id<NSDraggingInfo>)sender {
    NSURL *url=[[sender.draggingPasteboard readObjectsForClasses:@[NSURL.class] options:@{NSPasteboardURLReadingFileURLsOnlyKey:@YES}] firstObject];
    if([url.pathExtension.lowercaseString isEqual:@"glb"]){queue([@"glb:" stringByAppendingString:url.path]);return YES;}
    if([url.pathExtension.lowercaseString isEqual:@"vrma"]) {queue([@"motion:Idle:" stringByAppendingString:url.path]);return YES;}
    if(![@[@"vrm",@"moe2d"] containsObject:url.pathExtension.lowercaseString] && ![url.lastPathComponent.lowercaseString hasSuffix:@".model3.json"]) return NO;
    queue([@"inspectModel:" stringByAppendingString:url.path]); return YES;
}
-(void)choose:(NSMenuItem *)item {[self choose:item cancelled:nil];}
-(void)choose:(NSMenuItem *)item cancelled:(dispatch_block_t)cancelled {
    NSString *action=item.representedObject;
    BOOL locating=[action hasPrefix:@"locate:"] || [action hasPrefix:@"replace:"];
    BOOL animation=[action hasPrefix:@"vrma:"];
    BOOL media=[action hasPrefix:@"media:"];
    BOOL wearable=[action hasPrefix:@"wearFile:"];
    BOOL glb=wearable || [action isEqual:@"pickGlb"];
    if([action isEqual:@"scanDance"] || [action isEqual:@"pickVoice"]){
        BOOL dances=[action isEqual:@"scanDance"];
        modal=YES;[NSApp activateIgnoringOtherApps:YES];
        NSOpenPanel *panel=[NSOpenPanel openPanel];
        panel.canChooseDirectories=YES;panel.canChooseFiles=NO;panel.allowsMultipleSelection=NO;
        panel.level=pet.level+1;
        [panel beginWithCompletionHandler:^(NSModalResponse response){
            modal=NO;
            if(response!=NSModalResponseOK && cancelled)cancelled();
            if(response==NSModalResponseOK)queue([(dances?@"danceFolder:":@"voiceFolder:") stringByAppendingString:panel.URL.path]);
        }];
    } else if(media || glb || animation || locating || [action isEqual:@"import"]) {
        modal=YES;
        [NSApp activateIgnoringOtherApps:YES];
        NSOpenPanel *panel=[NSOpenPanel openPanel];
        if(locating)panel.prompt=tr([action hasPrefix:@"replace:"]?@"Keep settings":@"Locate VRM…");
        panel.allowedContentTypes=@[[UTType typeWithFilenameExtension:(glb?@"glb":animation?@"vrma":@"vrm")]];
        if(!media && !glb && !animation)panel.allowedContentTypes=@[[UTType typeWithFilenameExtension:@"vrm"],[UTType typeWithFilenameExtension:@"moe2d"],UTTypeJSON];
        if(media){
            NSMutableArray *types=[NSMutableArray new];
            for(NSString *ext in @[@"wav",@"mp3",@"ogg",@"aif",@"aiff",@"m4a",@"aac",@"flac"]){UTType *type=[UTType typeWithFilenameExtension:ext];if(type)[types addObject:type];}
            panel.allowedContentTypes=types;panel.prompt=tr(@"Choose audio…");
        }
        panel.allowsMultipleSelection=NO;
        NSArray *args=NSProcessInfo.processInfo.arguments;
        BOOL verifyPicker=[action isEqual:@"import"] && [args containsObject:@"-desktopTrace"] &&
            [args containsObject:@"-libraryTest"] && [args containsObject:@"-libraryPicker"];
        if(verifyPicker){
            NSUInteger start=[args indexOfObject:@"-libraryTest"];
            if(start+1<args.count)panel.directoryURL=[NSURL fileURLWithPath:[args[start+1] stringByDeletingLastPathComponent] isDirectory:YES];
        }
        panel.level=pet.level+1;
        [panel beginWithCompletionHandler:^(NSModalResponse response) {
            if(response==NSModalResponseOK) {
                if(verifyPicker)NSLog(@"LibraryPicked %@",panel.URL.lastPathComponent);
                NSString *prefix=media?[action stringByAppendingString:@":"]:locating?[action stringByAppendingString:@":"]:wearable?[@"wear:" stringByAppendingString:[action substringFromIndex:9]]:glb?@"glb:":animation?[NSString stringWithFormat:@"motion:%@:",[action substringFromIndex:5]]:@"open:";
                if([action isEqual:@"import"])prefix=@"inspectModel:";
                if([action hasPrefix:@"replace:"])prefix=[@"inspectUpdate:" stringByAppendingString:[action substringFromIndex:8]];
                if([action hasPrefix:@"replace:"])prefix=[prefix stringByAppendingString:@":"];
                queue([prefix stringByAppendingString:panel.URL.path]);
            }
            modal=NO;
            // The remote picker still owns key focus in the completion callback.
            // Restore after AppKit finishes routing the closing mouse/key event.
            if((locating || [action isEqual:@"import"]) && cancelled)
                dispatch_async(dispatch_get_main_queue(),cancelled);
            else if(response!=NSModalResponseOK && cancelled)cancelled();
        }];
        if(verifyPicker)NSLog(@"LibraryPanel %ld",(long)panel.windowNumber);
    } else if([action isEqual:@"reset"]) {if(stageMode)queue(@"compact");queue(@"resetWindow");}
    else if([action isEqual:@"hide"]) {
        if(stageMode)queue(@"compact");
        if(hidden || suppressed)revealPet(NO);else{hidden=YES;[pet orderOut:nil];}
    } else if([action isEqual:@"login"]) {
        if(@available(macOS 13,*)) {
            SMAppService *service=SMAppService.mainAppService;
            NSError *error=nil;
            if(service.status==SMAppServiceStatusEnabled) [service unregisterAndReturnError:&error];
            else [service registerAndReturnError:&error];
            if(error || service.status==SMAppServiceStatusRequiresApproval)
                queue([@"error:" stringByAppendingString:error.localizedDescription?:@"Check Login Items in System Settings"]);
            else queue(@"refresh");
        }
    } else queue(action);
}
@end
#include "MotionPanel.h"
#include "CharacterPanel.h"
#include "ReminderPanel.h"
#include "PackShelf.h"
#include "PetWindows.h"
#include "ModelReview.h"
#include "EdgeShelf.h"
static void syncTabVisibility(void){if(foldedSide){if(suppressed)[edgeTab orderOut:nil];else [edgeTab orderFrontRegardless];}}
static void populateAudioRules(void);
static void populateVisibility(void);
#include "QuickPanel.h"
static void refreshWindows(void){
    if(wheel.window.visible && [wheel.path.lastObject isEqual:@"petWindows"])[wheel render:YES];
}
#include "Hover.h"
static BOOL menuVisible(void){return wheel.window.visible;}
#include "Tuning.h"
#include "ChatPanel.h"
static void followPanels(void){
    static NSRect previous,screen;
    NSRect r=stageMode?stageActor:pet.frame;
    NSRect visible=pet.screen.visibleFrame;
    if(NSEqualRects(previous,r) && NSEqualRects(screen,visible))return;
    previous=r;screen=visible;
    if(wheel.window.visible && wheel.section>=0)[wheel place:NO];
    for(NSWindow *w in NSApp.windows)if(w.visible && [w isKindOfClass:PetalPanel.class])
        dockWindow(w,[(PetalPanel *)w design],NO);
}
#include "HomePanel.h"
#include "GardenCheck.h"
static void clearPanels(BOOL reopen) {
    [modelReview.panel close];modelReview=nil;
    [shelf.window close];shelf=nil;
    [panelRoutes removeAllObjects];openingRoute=nil;
    if(!reopen){[home.window close];home=nil;toneHue=0;toneSat=1;}
    [roleMessages.window close];roleMessages=nil;
    [shortcuts close];shortcuts=nil;
    if(reopen){
        if(studio.panel.visible)queue(@"studio");
        if(character.panel.visible)queue(@"character");
        if(expressionPanel.visible)queue(@"editor");
        if(reminders.timer.visible)queue(@"countdown");
        if(reminders.panel.visible)queue(@"reminders");
        if(chatPanel.panel.visible)queue(@"chat");
        if(dialogueSettings.panel.visible)queue(@"chatSettings");
        if(tuning.panel.visible)queue(@"tuning");
        if(guide.visible)queue(@"guide");
    }
    MMChat(NULL,-1);[wheel.window close];wheel=nil;[guide close];guide=nil;[tuning.panel close];tuning=nil;
    [character.panel close];character=nil;[studio.panel close];studio=nil;[expressionPanel close];expressionPanel=nil;
    [reminders.timer close];[reminders.panel close];reminders=nil;
}
void MMStyle(const char *json,int theme,int large){
    mainCall(^{
        strings=[NSJSONSerialization JSONObjectWithData:[NSData dataWithBytes:json length:strlen(json)] options:0 error:nil];
        accentIndex=theme;largeType=large;
        clearPanels(YES);
        if(noticeText){reminders=[ReminderPanel new];noticeText.target=reminders;}
    });
}
static GardenItem *entry(NSMenu *parent,NSString *title,NSString *command) {
    GardenItem *item=[[GardenItem alloc] initWithTitle:tr(title) action:command?@selector(choose:):NULL keyEquivalent:@""];
    item.identifier=title;item.target=drop; item.representedObject=command;
    [parent addItem:item]; return item;
}
static void fillMenu(NSMenu *parent,NSArray *rows) {
    for(NSDictionary *rowData in rows) {
        NSDictionary *item=rowData[@"node"]?:rowData;
        if(!item[@"title"]) { [parent addItem:NSMenuItem.separatorItem]; continue; }
        GardenItem *row=entry(parent,item[@"title"],item[@"action"]);
        row.section=rowData[@"section"];row.expand=[rowData[@"expand"] boolValue];
        if([item[@"literal"] boolValue]){row.title=item[@"title"];row.literal=YES;}
        row.toolTip=row.title;
        row.state=[item[@"checked"] boolValue]?NSControlStateValueOn:NSControlStateValueOff;
        if(item[@"children"]) {
            row.submenu=[NSMenu new];row.submenu.font=parent.font;
            fillMenu(row.submenu,item[@"children"]);
        }
    }
}
static void popup(void) {
    dispatch_async(dispatch_get_main_queue(),^{
        if(!menu || modal) return;
        showWheel();
    });
}
static id mouseMonitor;
static unsigned char mask[192*288];

static NSPoint localCursor;
static double lastMotion;
static BOOL visibleAt(NSPoint p) {
    NSRect r=pet.frame;
    if(!NSPointInRect(p,r) || hidden || suppressed)return NO;
    if(stageMode || !pass)return YES;
    for(int i=1;i<clipCount;i++) if(NSPointInRect(p,clips[i]))return NO;
    if(!hasMask)return YES;
    int x=limit((p.x-NSMinX(r))*192/NSWidth(r),0,191);
    int y=limit((p.y-NSMinY(r))*288/NSHeight(r),0,287);
    return mask[y*192+x]>=26;
}
void MMSetMask(const unsigned char *bytes,int count) {
    if(count!=sizeof(mask))return;
    mainCall(^{
        memcpy(mask,bytes,count);hasMask=YES;
        if(stageMode){
            int x0=192,x1=-1;
            for(int i=0;i<count;i++)if(mask[i]>=26){x0=MIN(x0,i%192);x1=MAX(x1,i%192);}
            NSRect r=pet.frame;CGFloat unit=NSWidth(r)/192;
            if(x1>=x0 && x1-x0<155)stageActor=NSMakeRect(NSMinX(r)+unit*x0,NSMinY(r),unit*(x1+1-x0),NSHeight(r));
        }else stageActor=NSZeroRect;
    });
}
static void pointerInput(NSPoint p,NSUInteger buttons,BOOL solid);
static void installPointerMonitor(void) {
    pet.acceptsMouseMovedEvents=YES;
    NSEventMask types=NSEventMaskLeftMouseDown|NSEventMaskLeftMouseDragged|NSEventMaskLeftMouseUp|NSEventMaskRightMouseDown|NSEventMaskMouseMoved;
    mouseMonitor=[NSEvent addLocalMonitorForEventsMatchingMask:types handler:^NSEvent *(NSEvent *event) {
        if(wheel.window.visible && event.window!=wheel.window && event.type==NSEventTypeLeftMouseDown)[wheel.window orderOut:nil];
        if(event.window==shortcuts && shortcuts){lastMotion=0;return event;}
        if(event.window!=pet || modal)return event;
        NSPoint p=[pet convertPointToScreen:event.locationInWindow];
        localCursor=p;lastMotion=CACurrentMediaTime();
        if(event.type==NSEventTypeMouseMoved)return event;
        if(stageMode==2){stageInput();return nil;}
        if(stageMode && persistentNotice && event.type==NSEventTypeLeftMouseDown){queue(@"dismiss");return nil;}
        if((stageMode || locked || interacting || usingProp) && event.type!=NSEventTypeRightMouseDown) {
            if(event.type==NSEventTypeLeftMouseDown && visibleAt(p)) {
                holding=YES;contact=p;
                // Preserve quick press/drag/release sequences between player frames.
                touchUntil=lastMotion+.28;
            }
            if(holding)holdPoint=p;
            if(event.type==NSEventTypeLeftMouseUp) holding=NO;
            return event;
        }
        if(event.type==NSEventTypeRightMouseDown) {
            if(visibleAt(p))popup();
        } else {
            pointerInput(p,event.type==NSEventTypeLeftMouseUp?0:1,visibleAt(p));
        }
        return event;
    }];
}

// QA only: route a short tap through the same event monitor as the real window.
// No global event posting, cursor movement or cross-process dispatch.
void MMCheckTap(float x,float y) {
    mainCall(^{
        if(!pet || ![NSProcessInfo.processInfo.arguments containsObject:@"-desktopTrace"])return;
        NSPoint p=NSMakePoint(x*NSWidth(pet.frame),y*NSHeight(pet.frame));
        for(NSNumber *kind in @[@(NSEventTypeLeftMouseDown),@(NSEventTypeLeftMouseUp)]){
            NSEvent *e=[NSEvent mouseEventWithType:kind.integerValue location:p modifierFlags:0
                timestamp:NSProcessInfo.processInfo.systemUptime windowNumber:pet.windowNumber context:nil
                eventNumber:0 clickCount:1 pressure:1];
            [NSApp postEvent:e atStart:NO];
        }
    });
}
int MMStart(int x,int y) {
    __block int ok=0;
    mainCall(^{
        for(NSWindow *w in NSApp.windows)
            if(w.isVisible && w.contentView && w.frame.size.height>200 && (!pet || w.frame.size.height>pet.frame.size.height)) pet=w;
        if(!pet) return;
        events=[NSMutableArray array];
        pet.styleMask=NSWindowStyleMaskBorderless;
        pet.opaque=NO; pet.backgroundColor=NSColor.clearColor; pet.hasShadow=NO;
        pet.movable=NO;
        pet.collectionBehavior=NSWindowCollectionBehaviorCanJoinAllSpaces|NSWindowCollectionBehaviorFullScreenAuxiliary;
        transparency(pet.contentView);
        drop=[[OrbitView alloc] initWithFrame:pet.contentView.bounds];
        drop.autoresizingMask=NSViewWidthSizable|NSViewHeightSizable;
        [drop registerForDraggedTypes:@[NSPasteboardTypeFileURL]];
        [pet.contentView addSubview:drop];
        tray=[NSStatusBar.systemStatusBar statusItemWithLength:NSVariableStatusItemLength];
        tray.button.image=[NSImage imageWithSystemSymbolName:@"face.smiling" accessibilityDescription:@"MoeMate"];
        tray.button.toolTip=@"MoeMate";
        lastActivity=CACurrentMediaTime();
        petNumber=argumentAfter(@"-petWindow").integerValue;
        if(petNumber){
            beginChild();
            if(x==INT_MIN)move(NSMakePoint(argumentAfter(@"-petX").intValue,argumentAfter(@"-petY").intValue));
        }
        if(x!=INT_MIN)move(NSMakePoint(x,y));else if(!petNumber)resetPosition();if(petNumber)remember();
        top=YES; pet.level=NSFloatingWindowLevel;
        enableRecall();installPointerMonitor();
        keyMonitor=[NSEvent addLocalMonitorForEventsMatchingMask:NSEventMaskKeyDown handler:^NSEvent *(NSEvent *e) {
            NSWindow *inputWindow=e.window?:NSApp.keyWindow;
            if(inputWindow && (inputWindow==chatPanel.panel || inputWindow==dialogueSettings.panel || inputWindow==reminders.panel || inputWindow==reminders.timer)){
                NSResponder *editor=inputWindow.firstResponder;
                if([editor isKindOfClass:NSTextView.class]){
                    NSTextView *text=(NSTextView *)editor;
                    if(text.hasMarkedText)return e;
                    NSEventModifierFlags flags=e.modifierFlags & (NSEventModifierFlagCommand|NSEventModifierFlagControl|NSEventModifierFlagOption);
                    if(flags==NSEventModifierFlagCommand){
                        switch(e.keyCode){
                            case 0:[text selectAll:nil];return nil;
                            case 6:if(e.modifierFlags&NSEventModifierFlagShift)[text.undoManager redo];else [text.undoManager undo];return nil;
                            case 7:if(text.editable && ![text.delegate isKindOfClass:NSSecureTextField.class])[text cut:nil];return nil;
                            case 8:if(![text.delegate isKindOfClass:NSSecureTextField.class])[text copy:nil];return nil;
                            case 9:if(text.editable)[text pasteAsPlainText:nil];return nil;
                        }
                    }
                }
                if(!modal && e.keyCode==53){
                    if(!e.isARepeat && persistentNotice)queue(@"dismiss");
                    else if(!e.isARepeat)[(PetalPanel *)inputWindow goBack:nil];
                    return nil;
                }
                return e;
            }
            if(!modal && !e.isARepeat && e.keyCode==122 && e.window==pet){showWheel();return nil;}
            if(!modal && e.keyCode==115 && e.window==pet){if(stageMode)queue(@"compact");queue(@"resetWindow");return nil;}
            if(wheel.window.visible && [wheel.window.firstResponder isKindOfClass:NSTextView.class]){
                if(e.keyCode==53){[wheel.window makeFirstResponder:nil];return nil;}
                return e;
            }
            if(NSApp.active && wheel.window.visible && !(e.modifierFlags&(NSEventModifierFlagCommand|NSEventModifierFlagOption|NSEventModifierFlagControl)) && [wheel key:e])return nil;
            if(e.window && e.window!=pet){
                if(!modal && e.keyCode==53 && [inputWindow isKindOfClass:PetalPanel.class]){
                    if(!e.isARepeat)[(PetalPanel *)inputWindow goBack:nil];
                    return nil;
                }
                return e;
            }
            if([e.window.firstResponder respondsToSelector:@selector(hasMarkedText)] && [(id<NSTextInputClient>)e.window.firstResponder hasMarkedText])return e;
            if((reminders && e.window==reminders.panel) || (character && e.window==character.panel) || (studio && e.window==studio.panel) || (expressionPanel && e.window==expressionPanel))return e;
            if(stageMode==2){stageInput();return nil;}
            if(!modal && stageMode && e.keyCode==53 && !persistentNotice && !usingProp){queue(@"compact");return nil;}
            if(!modal && (e.modifierFlags & NSEventModifierFlagCommand)) {
                NSString *key=e.charactersIgnoringModifiers.lowercaseString;
                if([key isEqual:@"o"]) {
                    if(e.modifierFlags & NSEventModifierFlagShift) {
                        NSMenuItem *item=[NSMenuItem new];
                        item.representedObject=@"vrma:Idle";
                        [drop choose:item];
                    } else queue(@"pick");
                    return nil;
                }
                if([key isEqual:@"["] || [key isEqual:@"]"] || [key isEqual:@"-"] || [key isEqual:@"="]) {
                    int steps=[key isEqual:@"["]?-2:[key isEqual:@"]"]?2:[key isEqual:@"-"]?-10:10;
                    queue([NSString stringWithFormat:@"depthStep:%d",steps]);
                    return nil;
                }
                if(e.keyCode==126 || e.keyCode==125) {
                    int steps=(e.modifierFlags & NSEventModifierFlagShift)?10:2;
                    queue([NSString stringWithFormat:@"heightStep:%d",e.keyCode==126?-steps:steps]);
                    return nil;
                }
            }
            if(!modal && !e.isARepeat && !(e.modifierFlags & (NSEventModifierFlagCommand|NSEventModifierFlagOption|NSEventModifierFlagControl))) {
                if(e.keyCode==53 && persistentNotice){queue(@"dismiss");return nil;}
                if(e.keyCode==53 && usingProp){queue(@"prop:None");return nil;}
                if((e.modifierFlags & NSEventModifierFlagShift) && [e.charactersIgnoringModifiers.lowercaseString isEqual:@"g"]){
                    NSMenuItem *fileItem=[NSMenuItem new];
                    fileItem.representedObject=@"wearFile:garment:";
                    [drop choose:fileItem];return nil;
                }
                NSDictionary *shortcuts=[menuStats[@"shortcuts"] isKindOfClass:NSDictionary.class]?menuStats[@"shortcuts"]:nil;
                NSString *action=shortcuts?shortcuts[e.charactersIgnoringModifiers.lowercaseString?:@""]:@{@"l":@"chat",@"q":@"wheel",@"u":@"tuning",@"m":@"menu",@"v":@"stage",@"j":@"portrait",@"r":@"reminders",@"g":@"glbPicker",@"t":@"useCustom",@"k":@"character",@"f":@"prop:Smoothie",@"c":@"prop:Cake",@"b":@"prop:Ball",@"p":@"studio",@"i":@"interact",@"e":@"editor",@"a":@"walkLeft",@"d":@"walkRight",@"s":@"sleep",@"w":@"wake",@"n":@"nextPose",@"h":@"smile"}[e.charactersIgnoringModifiers.lowercaseString?:@""];
                if(action){queue(action);return nil;}
            }
            return e;
        }];
        [pet orderFrontRegardless]; ok=1;
    });
    return ok;
}
static void populateVisibility(void){
    NSMenu *list=menuSource(menu,@"Hide for apps").submenu;
    if(!list)return;
    [list removeAllItems];
    NSMutableDictionary *names=[NSMutableDictionary dictionary];
    for(NSString *key in blocked)names[key]=key;
    for(NSRunningApplication *app in NSWorkspace.sharedWorkspace.runningApplications){
        NSString *key=app.bundleIdentifier;
        if(app.activationPolicy==NSApplicationActivationPolicyRegular && key.length && ![key isEqual:NSBundle.mainBundle.bundleIdentifier])
            names[key]=app.localizedName?:key;
    }
    NSArray *keys=[names keysSortedByValueUsingSelector:@selector(localizedStandardCompare:)];
    for(int saved=1;saved>=0;saved--)for(NSString *key in keys){
        if([blocked containsObject:key]!=saved)continue;
        GardenItem *row=entry(list,key,[@"rule:" stringByAppendingString:key]);
        row.literal=YES;row.title=names[key];row.toolTip=key;row.state=saved;
    }
    if(blocked.count)entry(list,@"Clear hidden-app rules",@"rules-clear");
}
static void populateAudioRules(void){
    NSMenu *list=menuSource(menu,@"When these apps run").submenu;
    if(!list)return;
    [list removeAllItems];
    entry(list,@"Any app",@"audioRule:").state=allowedApps.count?0:1;
    NSMutableDictionary *names=[NSMutableDictionary dictionary];
    for(NSString *key in allowedApps)names[key]=key;
    for(NSRunningApplication *app in NSWorkspace.sharedWorkspace.runningApplications){
        NSString *key=app.bundleIdentifier;
        if(app.activationPolicy==NSApplicationActivationPolicyRegular && key.length && ![key isEqual:NSBundle.mainBundle.bundleIdentifier])
            names[key]=app.localizedName?:key;
    }
    NSArray *ordered=[names keysSortedByValueUsingSelector:@selector(localizedStandardCompare:)];
    for(NSString *key in ordered){
        GardenItem *row=entry(list,key,[@"audioRule:" stringByAppendingString:key]);
        row.literal=YES;row.title=names[key];row.toolTip=key;
        row.state=[allowedApps containsObject:key]?1:0;
    }
}
void MMMenu(const char *json,int pinned,int clickThrough,int sit,float anchor) {
    mainCall(^{
        NSDictionary *data=[NSJSONSerialization JSONObjectWithData:[NSData dataWithBytes:json length:strlen(json)] options:0 error:nil];
        toneHue=[data[@"uiHueShift"] doubleValue]+presetShift([data[@"theme"] integerValue]);
        toneSat=data[@"uiSaturation"]?[data[@"uiSaturation"] doubleValue]:1;
        BOOL changedActor=![menuStats[@"currentKey"] isEqual:data[@"currentKey"]];
        menuStats=data;
        if(changedActor && shelf.window.visible && [shelf.screen isEqual:@"detail"])[shelf render:@"detail"];
        if(roleMessages.window.visible){
            if(![roleMessages.session isEqual:data[@"eventRevision"]])[roleMessages.window close];
            else if(!roleMessages.editing)[roleMessages list];
        }
        tray.button.title=[data[@"busy"] boolValue]?@" …":petNumber?[NSString stringWithFormat:@" %ld",(long)petNumber]:@"";
        reportWindow();
        top=pinned; pass=clickThrough;
        locked=[data[@"locked"] boolValue];
        foldEnabled=[data[@"edgeHide"] boolValue];
        if(foldedSide && (!foldEnabled || locked))revealPet(NO);
        if(locked){dragging=NO;detach();}
        if(edge!=sit)detach();
        edge=sit; ratio=anchor;
        pet.level=(stageMode || top)?NSFloatingWindowLevel:NSNormalWindowLevel;
        menu=[NSMenu new];menu.font=[NSFont menuFontOfSize:largeType?17:0];
        if(![blocked isEqual:data[@"blocked"]])revealException=nil;
        blocked=data[@"blocked"]?:@[];
        fillMenu(menu,data[@"rows"]);
        allowedApps=data[@"allowedApps"]?:@[];
        populateAudioRules();
        menu.delegate=drop;
        appRule=entry(menu,@"Hide while using this app",@"rule:");appRule.section=@"desktop";
        populateVisibility();
        if(@available(macOS 13,*)) entry(menu,@"Open at login",@"login").state=SMAppService.mainAppService.status==SMAppServiceStatusEnabled?1:0;
        entry(menu,@"Quit MoeMate",@"quit").keyEquivalent=@"q";
        tray.button.target=drop;tray.button.action=@selector(openGarden:);
        [tray.button sendActionOn:NSEventMaskLeftMouseUp|NSEventMaskRightMouseUp];
        if(home.window.visible)[home sync];
        if(wheel.window.visible)[wheel render:YES];
    });
}
static void pointerInput(NSPoint p,NSUInteger buttons,BOOL solid) {
    if(!dragging) {
        if(!(buttons&1) || !solid || modal)return;
        start=p;origin=pet.frame.origin;dragging=YES;moved=NO;

    }
    CGFloat dx=p.x-start.x,dy=p.y-start.y;
    if(!moved && hypot(dx,dy)*pet.backingScaleFactor>=10) {
        moved=YES;detach();
    }
    if(moved) {
        NSPoint before=pet.frame.origin;
        move(NSMakePoint(origin.x+dx,origin.y+dy));
        dragX+=pet.frame.origin.x-before.x;
        dragY+=pet.frame.origin.y-before.y;
    }
    if(!(buttons&1)) {
        dragging=NO;
        double now=CACurrentMediaTime();
        if(!moved)queue(@"touch");
        if(moved) {
            if(foldEnabled && !locked && !stageMode && !usingProp && !interacting){
                NSScreen *screen=pet.screen?:NSScreen.mainScreen;
                int side=nearEdge(p,screen.frame,screen.backingScaleFactor);
                if(side)foldPet(screen,side);
                if(foldedSide){lastRelease=now;return;}
            }
            if(now-lastRelease>=.275) follow(YES);
            lastRelease=now;
            remember();
        }
    }
}
const char *MMPollHead(float *state,float headX,float headY,float elapsed,float duration,float speed,int index) {
    mainCall(^{
        static double last;
        // Unity can reset or replace its backing layer after a window resize.
        // Repair the current hierarchy, including layers created after MMStage returns.
        transparency(pet.contentView);
        double now=CACurrentMediaTime();
        if(now-last>=1.0/15) {
            if(!dragging && !modal && (blocked.count || suppressed))
                frontApp(NSWorkspace.sharedWorkspace.frontmostApplication.bundleIdentifier);
            follow(NO);positionNotice();last=now;
            if(stageMode && (suppressed || hidden))queue(@"compact");
            if(stageMode==2 && now-enteredStage>.35 && idleSeconds()<.30)queue(@"compact");
        }
        NSPoint p=now-lastMotion<.18?localCursor:NSEvent.mouseLocation;
        if(dragging && now-lastMotion>.35 && !(NSEvent.pressedMouseButtons&1))pointerInput(localCursor,0,YES);
        NSRect r=pet.frame;
        ringHead=NSMakePoint(headX,headY);
        if(wheel.window.visible && wheel.section<0)[wheel tick:NSEvent.mouseLocation time:now];
        if(wheel.window.visible && wheel.section==5 && !wheel.player.hidden)
            [wheel.player update:elapsed duration:duration rate:speed index:index];
        followPanels();updateBar(NSEvent.mouseLocation);
        hit=visibleAt(p);
        if(holding && now-lastMotion>.35 && !(NSEvent.pressedMouseButtons&1))holding=NO;
        BOOL ignore=!stageMode && pass && !dragging && !holding && !hit;
        if(!modal && pet.ignoresMouseEvents!=ignore) pet.ignoresMouseEvents=ignore;
        state[0]=(p.x-NSMinX(r))/NSWidth(r);state[1]=(p.y-NSMinY(r))/NSHeight(r);
        state[2]=dragging && moved;state[3]=snapped;state[4]=hidden || suppressed;
        state[5]=pet.ignoresMouseEvents;state[6]=pet.isOpaque;
        state[7]=(float)clipCount;
        for(int i=0;i<clipCount;i++) {
            state[8+i*4]=(NSMinX(clips[i])-NSMinX(r))/NSWidth(r);
            state[9+i*4]=(NSMinY(clips[i])-NSMinY(r))/NSHeight(r);
            state[10+i*4]=(NSMaxX(clips[i])-NSMinX(r))/NSWidth(r);
            state[11+i*4]=(NSMaxY(clips[i])-NSMinY(r))/NSHeight(r);
        }
        NSRect area=(pet.screen?:NSScreen.screens.firstObject).visibleFrame;
        CGFloat scale=MAX(1,pet.backingScaleFactor);
        state[60]=MAX(0,NSMinX(r)-NSMinX(area))*scale;
        state[61]=MAX(0,NSMaxX(area)-NSMaxX(r))*scale;
        state[62]=dragX*scale; state[63]=dragY*scale;dragX=dragY=0;
        // Preserve the existing nonzero pause contract for autonomous motion.
        // Browsing settings must not pause an already requested dance.
        state[64]=(dragging || modal)?1:((wheel.window.visible && wheel.section!=5)?2:0);
        state[65]=holding || ((stageMode || locked || interacting || usingProp) && now<touchUntil);
        if(state[65]) {
            state[0]=(holdPoint.x-NSMinX(r))/NSWidth(r);
            state[1]=(holdPoint.y-NSMinY(r))/NSHeight(r);
        }
        BOOL panelVisible=shelf.window.visible || home.window.visible || roleMessages.window.visible || dialogueSettings.panel.visible || chatPanel.panel.visible || wheel.window.visible || guide.visible || tuning.panel.visible || studio.panel.visible || character.panel.visible || expressionPanel.visible || reminders.panel.visible || reminders.timer.visible;
        state[68]=panelVisible?0:idleSeconds();
        // Additive input flag: all panels block touch, including the dance browser.
        // Keep state[64]'s animation pause contract and the 71-float ABI unchanged.
        state[69]=(holding?1:0)|(dragging?2:0)|(interacting?4:0)|(usingProp?8:0)|((modal || panelVisible)?16:0);
        state[66]=(contact.x-NSMinX(r))/NSWidth(r);
        state[67]=(contact.y-NSMinY(r))/NSHeight(r);
        state[70]=eventSounds;eventSounds=0;
        result=events.firstObject;
        openingRoute=nil;
        if(result){
            NSNumber *index=@(eventIndex++);
            openingRoute=panelRoutes[index];
            [panelRoutes removeObjectForKey:index];
            [events removeObjectAtIndex:0];
        }
    });
    return result.UTF8String;
}
void MMPick(const char *action) {
    NSString *value=action?[NSString stringWithUTF8String:action]:nil;
    if(!value)return;
    mainCall(^{NSMenuItem *item=[NSMenuItem new];item.representedObject=[value isEqual:@"pick"]?@"import":value;[drop choose:item];});
}
void MMCommand(int command) {
    mainCall(^{
        if(command==16)checkGarden();
        if(command==17 && [argumentAfter(@"-motionCheck") isEqual:@"rollback"] &&
           [NSProcessInfo.processInfo.arguments containsObject:@"-desktopTrace"]){
            NSLog(@"SessionWindows %ld %ld",(long)pet.windowNumber,(long)(chatPanel.panel.visible?chatPanel.panel.windowNumber:0));
        }
        if(command==14)showWheel();
        if(command>=18 && command<=22)homeCommand(command);
        if(command==15)tutorial();
        if(command==13){
            releaseInput();
        }
        if(command==12){NSMenuItem *item=[NSMenuItem new];item.representedObject=@"pickGlb";[drop choose:item];}
        if(command==11 && !snapped && !wheel.window.visible && !modal && !usingProp && !holding){follow(YES);if(snapped)remember();}
        if(command==9 || command==10){usingProp=command==9;holding=NO;touchUntil=0;}
        if(command==7 || command==8){
            if(dragging)pointerInput(localCursor,0,YES);
            interacting=command==7;holding=NO;touchUntil=0;
        }
        if(command==1) popup();
        if(command==2) [drop choose:[menu itemWithTitle:tr(@"Import VRM…")]];
        if(command==3 && !stageMode)revealPet(YES);
        if(command==5)detach();
        if(command==6 && [NSProcessInfo.processInfo.arguments containsObject:@"-desktopTrace"] &&
           [NSProcessInfo.processInfo.arguments containsObject:@"-motionCheck"]) {
            NSPoint center=NSMakePoint(NSMidX(pet.frame),NSMidY(pet.frame));
            __block int step=0;
            localCursor=center;lastMotion=CACurrentMediaTime();
            pointerInput(center,1,YES);
            [NSTimer scheduledTimerWithTimeInterval:1.0/30 repeats:YES block:^(NSTimer *timer) {
                if(!pet || !dragging) { [timer invalidate];return; }
                double t=++step/45.0;
                localCursor=NSMakePoint(center.x+110*sin(t*M_PI),center.y+35*t);
                lastMotion=CACurrentMediaTime();
                pointerInput(localCursor,step<45?1:0,YES);
                if(step>=45)[timer invalidate];
            }];
        }
        if(command==4) {
            disableRecall();endWindows();MMSenseStart(0);MMStage(0);MMNotice(NULL,0);clearPanels(NO);strings=nil;portraitArt=nil;hasMask=NO;stageActor=NSZeroRect;[reminders.panel close];reminders=nil;
            [character.panel close];character=nil;[studio.panel close];studio=nil;[expressionPanel close];expressionPanel=nil;holding=interacting=NO;
            [NSStatusBar.systemStatusBar removeStatusItem:tray];
            if(mouseMonitor) [NSEvent removeMonitor:mouseMonitor];
            mouseMonitor=nil;
            if(keyMonitor) [NSEvent removeMonitor:keyMonitor];
            [drop removeFromSuperview];
            blocked=nil;appRule=nil;keyMonitor=nil; tray=nil; menu=nil; drop=nil; pet=nil; events=nil;
        }
    });
}
