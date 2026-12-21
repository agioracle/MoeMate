// Coordinates here are AppKit screen points, independent of the Unity backing scale.
static NSRect dockTarget(NSRect actor,NSRect screen,NSSize design,BOOL preferRight){
    const CGFloat gap=12;
    CGFloat left=NSMinX(actor)-NSMinX(screen)-gap;
    CGFloat right=NSMaxX(screen)-NSMaxX(actor)-gap;
    BOOL onRight=preferRight ? (right>=design.width || right>=left) : (left<design.width && right>left);
    CGFloat available=MAX(1,onRight?right:left);
    CGFloat scale=MIN(1,MIN(available/design.width,NSHeight(screen)/design.height));
    CGFloat w=floor(design.width*scale),h=floor(design.height*scale);
    return NSMakeRect(onRight?NSMaxX(actor)+gap:NSMinX(actor)-gap-w,
        round(MAX(NSMinY(screen),MIN(NSMaxY(screen)-h,NSMidY(actor)-h/2))),w,h);
}
static NSRect stageActor;
static void dockWindow(NSWindow *panel,NSSize design,BOOL initial){
    if(!pet || !panel)return;
    NSRect screen=(pet.screen?:NSScreen.mainScreen).visibleFrame;
    NSRect actor=pet.frame;
    if(stageMode){
        actor=NSIsEmptyRect(stageActor)?NSInsetRect(actor,NSWidth(actor)*.33,0):stageActor;
    }
    NSRect target=dockTarget(actor,screen,design,initial?NSMidX(actor)<=NSMidX(screen):NSMidX(panel.frame)>NSMidX(actor));
    if(NSEqualRects(panel.frame,target))return;
    if(NSEqualSizes(target.size,panel.frame.size))[panel setFrameOrigin:target.origin];
    else {
        [panel setFrame:target display:NO];
        [panel.contentView setBoundsSize:design];
        panel.contentView.needsDisplay=YES;
    }
}
static BOOL canAnimate(void){return !NSWorkspace.sharedWorkspace.accessibilityDisplayShouldReduceMotion;}
static void bloom(NSView *view,CGFloat from,CGFloat duration){
    if(!canAnimate())return;
    view.wantsLayer=YES;
    CAKeyframeAnimation *pop=[CAKeyframeAnimation animationWithKeyPath:@"transform.scale"];
    pop.values=@[@(from),@1.025,@1];pop.keyTimes=@[@0,@.74,@1];pop.duration=duration;
    [view.layer addAnimation:pop forKey:@"bloom"];
}
static NSImage *portraitArt;
static void paintPortrait(NSRect rect){
    if(!portraitArt)return;
    [NSGraphicsContext saveGraphicsState];
    NSGraphicsContext.currentContext.imageInterpolation=NSImageInterpolationHigh;
    NSShadow *shadow=[NSShadow new];shadow.shadowColor=[accent() colorWithAlphaComponent:.26];shadow.shadowBlurRadius=5;shadow.shadowOffset=NSMakeSize(1,-2);[shadow set];
    [portraitArt drawInRect:rect fromRect:NSZeroRect operation:NSCompositingOperationSourceOver fraction:1 respectFlipped:YES hints:nil];
    [NSGraphicsContext restoreGraphicsState];
}
