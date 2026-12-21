// Distances in the source settings are backing pixels. AppKit desktop coordinates are points.
#import <Carbon/Carbon.h>
static BOOL foldEnabled;
static int foldedSide;
static NSNumber *foldedScreen;
static NSPanel *edgeTab;
static double foldedAt,foldCooldown;
static id screenObserver;
static EventHotKeyRef recallKey;
static EventHandlerRef recallHandler;
static BOOL outsideEdge(NSRect frame,NSRect other,int side,CGFloat scale){
    CGFloat dx=side<0?NSMinX(frame)-NSMaxX(other):NSMinX(other)-NSMaxX(frame);
    CGFloat overlap=MIN(NSMaxY(frame),NSMaxY(other))-MAX(NSMinY(frame),NSMinY(other));
    return fabs(dx)*scale<=6 && overlap*scale>=32;
}
static int nearEdge(NSPoint p,NSRect frame,CGFloat scale){
    if(p.y<NSMinY(frame) || p.y>NSMaxY(frame))return 0;
    if(fabs(p.x-NSMinX(frame))*scale<=12)return -1;
    if(fabs(p.x-NSMaxX(frame))*scale<=12)return 1;
    return 0;
}
static NSRect tabFrame(NSRect area,int side,CGFloat center){
    return NSMakeRect(side<0?NSMinX(area):NSMaxX(area)-32,round(limit(center-38,NSMinY(area),NSMaxY(area)-76)),32,76);
}
static void revealPet(BOOL home){
    if(!pet)return;
    if(stageMode)queue(@"compact");
    [edgeTab orderOut:nil];foldedSide=0;foldedScreen=nil;
    foldCooldown=CACurrentMediaTime()+.3;
    hidden=suppressed=NO;
    revealException=[NSWorkspace.sharedWorkspace.frontmostApplication.bundleIdentifier copy];
    if(home){
        if(stageMode)queue(@"resetWindow");
        else resetPosition();
    }else{
        move(pet.frame.origin);
        [pet orderFrontRegardless];
    }
}
@interface MMRecall : NSButton
@end
@implementation MMRecall
-(BOOL)acceptsFirstMouse:(NSEvent *)event{return YES;}
-(void)drawRect:(NSRect)dirty{
    pill(NSInsetRect(self.bounds,0,1),14,ink(0x344561));
    starLine(NSInsetRect(self.bounds,1,2),13,gold());
    starDiamond(NSMakePoint(16,18),5,gold());
    caption(foldedSide<0?@"›":@"‹",NSMakeRect(1,22,30,35),27,ivory(),NSTextAlignmentCenter);
    if(petNumber)caption(@(petNumber).stringValue,NSMakeRect(0,54,32,17),12,gold(),NSTextAlignmentCenter);
    else dot(16,62,2,gold());
}
-(void)mouseDown:(NSEvent *)e{if(e.clickCount>1)revealPet(NO);}
-(void)mouseUp:(NSEvent *)e{if(foldedSide)revealPet(NO);}
-(void)mouseDragged:(NSEvent *)e{
    if(!foldedSide || CACurrentMediaTime()-foldedAt<.12)return;
    NSPoint p=[self.window convertPointToScreen:e.locationInWindow];
    if((p.x-NSMidX(self.window.frame))*-foldedSide*self.window.backingScaleFactor>=24)revealPet(NO);
}
-(void)performClick:(id)sender{revealPet(NO);}
-(BOOL)accessibilityPerformPress{revealPet(NO);return YES;}
@end
static void foldPet(NSScreen *screen,int side){
    if(!pet || !side || stageMode || locked || suppressed || hidden || !foldEnabled || CACurrentMediaTime()<foldCooldown)return;
    for(NSScreen *other in NSScreen.screens)
        if(other!=screen && outsideEdge(screen.frame,other.frame,side,screen.backingScaleFactor))return;
    NSRect area=screen.visibleFrame;
    NSRect tab=tabFrame(area,side,NSMidY(pet.frame));
    detach();
    move(NSMakePoint(side<0?NSMinX(area):NSMaxX(area)-NSWidth(pet.frame),NSMinY(pet.frame)));
    remember();
    if(!edgeTab){
        edgeTab=[[NSPanel alloc] initWithContentRect:tab styleMask:NSWindowStyleMaskBorderless|NSWindowStyleMaskNonactivatingPanel backing:NSBackingStoreBuffered defer:NO];
        edgeTab.opaque=NO;edgeTab.backgroundColor=NSColor.clearColor;edgeTab.hasShadow=NO;
        edgeTab.hidesOnDeactivate=NO;edgeTab.level=NSFloatingWindowLevel;
        edgeTab.collectionBehavior=NSWindowCollectionBehaviorCanJoinAllSpaces|NSWindowCollectionBehaviorFullScreenAuxiliary;
        MMRecall *button=[[MMRecall alloc] initWithFrame:NSMakeRect(0,0,32,76)];
        button.bordered=NO;button.title=@"";button.wantsLayer=YES;
        edgeTab.contentView=button;
    }
    foldedAt=CACurrentMediaTime();foldedScreen=screen.deviceDescription[@"NSScreenNumber"];foldedSide=side;
    hidden=YES;[pet orderOut:nil];[edgeTab setFrame:tab display:NO];
    edgeTab.contentView.toolTip=tr(@"Reveal");edgeTab.contentView.accessibilityLabel=tr(@"Reveal");
    edgeTab.contentView.needsDisplay=YES;[edgeTab orderFrontRegardless];
    if(canAnimate()){
        CABasicAnimation *slide=[CABasicAnimation animationWithKeyPath:@"transform.translation.x"];
        slide.fromValue=@(side*28);slide.toValue=@0;slide.duration=.1;
        slide.timingFunction=[CAMediaTimingFunction functionWithName:kCAMediaTimingFunctionEaseOut];
        [edgeTab.contentView.layer addAnimation:slide forKey:@"recall"];
    }
}
static void updateScreens(void){
    if(!pet || stageMode)return;
    if(foldedSide){
        for(NSScreen *s in NSScreen.screens)if([s.deviceDescription[@"NSScreenNumber"] isEqual:foldedScreen]){
            for(NSScreen *other in NSScreen.screens)if(other!=s && outsideEdge(s.frame,other.frame,foldedSide,s.backingScaleFactor)){revealPet(YES);return;}
            [edgeTab setFrame:tabFrame(s.visibleFrame,foldedSide,NSMidY(pet.frame)) display:YES];return;
        }
        revealPet(YES);
    }else{move(pet.frame.origin);remember();}
}
static OSStatus recallEvent(EventHandlerCallRef next,EventRef e,void *data){
    EventHotKeyID code;
    if(GetEventParameter(e,kEventParamDirectObject,typeEventHotKeyID,NULL,sizeof(code),NULL,&code)!=noErr ||
       code.signature!='MoeR' || code.id!=13)return eventNotHandledErr;
    revealPet(YES);return noErr;
}
static void enableRecall(void){
    screenObserver=[NSNotificationCenter.defaultCenter addObserverForName:NSApplicationDidChangeScreenParametersNotification object:nil queue:NSOperationQueue.mainQueue usingBlock:^(NSNotification *note){updateScreens();}];
    if(petNumber)return;
    EventTypeSpec type={kEventClassKeyboard,kEventHotKeyPressed};
    if(InstallApplicationEventHandler(recallEvent,1,&type,NULL,&recallHandler)==noErr){
        EventHotKeyID key={'MoeR',13};
        if(RegisterEventHotKey(kVK_ANSI_M,cmdKey|optionKey|shiftKey,key,GetApplicationEventTarget(),0,&recallKey)!=noErr)recallKey=NULL;
    }
}
static void disableRecall(void){
    if(screenObserver)[NSNotificationCenter.defaultCenter removeObserver:screenObserver];
    screenObserver=nil;
    if(recallKey)UnregisterEventHotKey(recallKey);
    if(recallHandler)RemoveEventHandler(recallHandler);
    recallKey=NULL;recallHandler=NULL;
    [edgeTab close];edgeTab=nil;foldedScreen=nil;foldedSide=0;hidden=suppressed=NO;revealException=nil;
}
