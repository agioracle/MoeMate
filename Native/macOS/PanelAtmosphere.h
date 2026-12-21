// Two independent populations, prewarmed at different points in their lifetimes.
// Text and input controls stay above the particle plane.
static CGFloat particleUnit(uint32_t *seed){
    *seed=*seed*1664525u+1013904223u;
    return (*seed>>8)/16777216.;
}
static CGImageRef softTile(void){
    static CGImageRef image;
    static dispatch_once_t once;
    dispatch_once(&once,^{
        CGColorSpaceRef rgb=CGColorSpaceCreateDeviceRGB();
        CGContextRef c=CGBitmapContextCreate(NULL,96,96,8,0,rgb,(CGBitmapInfo)kCGImageAlphaPremultipliedLast);
        CGColorSpaceRelease(rgb);
        for(int i=0;i<20;i++){
            CGFloat inset=5+i;
            CGContextSetRGBFillColor(c,.56,.636,1,.12);
            CGContextFillRect(c,CGRectInset(CGRectMake(0,0,96,96),inset,inset));
        }
        image=CGBitmapContextCreateImage(c);CGContextRelease(c);
    });
    return image;
}
static CAKeyframeAnimation *phaseCurve(NSString *key,NSArray *values){
    CAKeyframeAnimation *a=[CAKeyframeAnimation animationWithKeyPath:key];
    a.keyTimes=@[@0,@.1,@.75,@1];a.values=values;return a;
}
@interface PanelAtmosphere : NSView
@property(nonatomic,strong) CALayer *motifs;
@property(nonatomic) BOOL annulus;
-(void)syncParticles;
@end
@implementation PanelAtmosphere
-(void)viewDidMoveToWindow {
    [super viewDidMoveToWindow];
    [NSNotificationCenter.defaultCenter removeObserver:self name:NSWindowDidChangeOcclusionStateNotification object:nil];
    [NSWorkspace.sharedWorkspace.notificationCenter removeObserver:self name:NSWorkspaceAccessibilityDisplayOptionsDidChangeNotification object:nil];
    if(self.window){
        [NSNotificationCenter.defaultCenter addObserver:self selector:@selector(visibility:) name:NSWindowDidChangeOcclusionStateNotification object:self.window];
        [NSWorkspace.sharedWorkspace.notificationCenter addObserver:self selector:@selector(visibility:) name:NSWorkspaceAccessibilityDisplayOptionsDidChangeNotification object:nil];
    }
    [self syncParticles];
}
-(void)visibility:(NSNotification *)note{[self syncParticles];}
-(void)viewDidHide{[super viewDidHide];[self syncParticles];}
-(void)viewDidUnhide{[super viewDidUnhide];[self syncParticles];}
-(void)syncParticles {
    NSRect bounds=self.bounds;
    BOOL active=canAnimate() && self.window && (self.window.occlusionState&NSWindowOcclusionStateVisible) &&
        !self.hiddenOrHasHiddenAncestor && (_annulus || (NSWidth(bounds)==482 && NSHeight(bounds)==705));
    if(!active){[_motifs removeFromSuperlayer];_motifs=nil;return;}
    if(_motifs.superlayer==self.layer || !self.layer)return;
    [CATransaction begin];[CATransaction setDisableActions:YES];
    CALayer *plane=[CALayer layer];plane.frame=bounds;plane.masksToBounds=YES;
    if(_annulus){
        CAShapeLayer *mask=[CAShapeLayer layer];mask.frame=bounds;
        CGPathRef oval=CGPathCreateWithEllipseInRect(CGRectInset(bounds,30,30),NULL);
        mask.path=oval;CGPathRelease(oval);mask.fillColor=nil;mask.strokeColor=NSColor.whiteColor.CGColor;
        mask.lineWidth=58;plane.mask=mask;
    }else plane.cornerRadius=17;
    // Use repeatable placements in the screenshot fixture only.
    uint32_t seed=[NSProcessInfo.processInfo.arguments containsObject:@"garden"]?0x42d491ab:arc4random();
    for(int i=0;i<(_annulus?56:172);i++){
        BOOL soft=i<(_annulus?12:60);
        CGFloat life=2+particleUnit(&seed)*(soft?2:3);
        CGFloat side=soft?(.5+12.07*particleUnit(&seed))*6.75:(.1+.4*particleUnit(&seed))*23;
        CGFloat alpha=soft?.049:.086;
        CGFloat x=particleUnit(&seed)*NSWidth(bounds),y=particleUnit(&seed)*NSHeight(bounds);
        CALayer *tile=[CALayer layer];tile.bounds=CGRectMake(0,0,side,side);tile.position=CGPointMake(x,y);
        tile.transform=CATransform3DMakeRotation(particleUnit(&seed)*M_PI,0,0,1);
        if(soft)tile.contents=(__bridge id)softTile();else tile.backgroundColor=ink(0x9297ff).CGColor;
        tile.opacity=0;
        CGFloat run=(soft?10:28)*(.6+particleUnit(&seed));
        CABasicAnimation *drift=[CABasicAnimation animationWithKeyPath:@"position"];
        drift.fromValue=[NSValue valueWithPoint:NSMakePoint(x,y)];
        drift.toValue=[NSValue valueWithPoint:NSMakePoint(x+run*(particleUnit(&seed)-.5),y+(self.flipped?-run:run))];
        CAAnimationGroup *group=[CAAnimationGroup animation];
        group.animations=@[phaseCurve(@"opacity",@[@0,@(alpha),@(alpha*.5),@0]),
                           phaseCurve(@"transform.scale",@[@1,@.96,@.38,@.01]),drift];
        for(CAAnimation *a in group.animations)a.duration=life;
        group.duration=life;group.repeatCount=HUGE_VALF;group.timeOffset=particleUnit(&seed)*life;
        [plane addSublayer:tile];[tile addAnimation:group forKey:@"drift"];
    }
    [self.layer insertSublayer:plane atIndex:0];_motifs=plane;
    if([NSProcessInfo.processInfo.arguments containsObject:@"-desktopTrace"])
        NSLog(@"UI particles %@ %lu",NSStringFromClass(self.class),(unsigned long)plane.sublayers.count);
    [CATransaction commit];
}
@end
