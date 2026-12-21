// The automatic mode never takes focus. The menu bar remains a recovery path.
static NSRect compactFrame;

static double lastActivity,enteredStage;
static double idleSeconds(void) {
    return MIN(CACurrentMediaTime()-lastActivity,
        CGEventSourceSecondsSinceLastEventType(kCGEventSourceStateCombinedSessionState,kCGAnyInputEventType));
}
static void releaseInput(void) {
    dragging=holding=usingProp=interacting=moved=NO;
    touchUntil=dragX=dragY=0;
    endWalk();
}
void MMStage(int mode) {
    mainCall(^{
        if(!pet || stageMode==mode)return;
        lastActivity=enteredStage=CACurrentMediaTime();
        releaseInput();
        detach();
        if(!stageMode)compactFrame=pet.frame;
        stageMode=mode;
        NSRect area=(pet.screen?:NSScreen.mainScreen).visibleFrame;
        [pet setFrame:mode?area:safeFrame(compactFrame) display:YES];
        pet.ignoresMouseEvents=NO;
        pet.level=(mode || top)?NSFloatingWindowLevel:NSNormalWindowLevel;
        if(!hidden && !suppressed)[pet orderFrontRegardless];
        if(mode==1){[NSApp activateIgnoringOtherApps:YES];[pet makeKeyWindow];}
    });
}
static void stageInput(void) {
    lastActivity=CACurrentMediaTime();
    if(stageMode==2)queue(@"compact");
}
