// Like the radial menu, the bar uses a 300 backing-pixel design width.
static const CGFloat barWidth=300,barHeight=68,barInset=16,actionRadius=26;
static NSRect shortcutFrame(NSRect actor,CGFloat backing){
    CGFloat scale=MIN(1/MAX(1,backing),MIN(NSWidth(actor)/barWidth,NSHeight(actor)/(barHeight+barInset)));
    CGFloat width=floor(barWidth*scale),height=floor(barHeight*scale);
    return NSMakeRect(round(NSMidX(actor)-width*.5),NSMinY(actor)+floor(barInset*scale),width,height);
}
@interface SweetAction : NSButton
@property(nonatomic) BOOL hot;
@end
@implementation SweetAction
-(void)drawRect:(NSRect)dirty{
    BOOL hot=_hot || self.highlighted;
    NSRect disc=NSInsetRect(self.bounds,3,8);
    pill(disc,actionRadius,hot?ivory():ink(0x1a2943));
    starLine(disc,actionRadius,hot?gold():rim());
    NSInteger tags[]={1,2,13,5,17};
    [NSGraphicsContext saveGraphicsState];
    NSAffineTransform *t=[NSAffineTransform transform];[t translateXBy:13 yBy:18];[t scaleBy:32./24];[t concat];
    starIcon(tags[self.tag],hot?plum():ivory());
    [NSGraphicsContext restoreGraphicsState];
}
-(void)setHot:(BOOL)value{
    if(_hot==value)return;
    _hot=value;self.needsDisplay=YES;
    if(value)bloom(self,.89,.145);
    if(canAnimate()){
        CABasicAnimation *lift=[CABasicAnimation animationWithKeyPath:@"transform.translation.y"];
        lift.fromValue=@(value?0:2);lift.toValue=@(value?2:0);lift.duration=.12;
        lift.fillMode=kCAFillModeForwards;lift.removedOnCompletion=NO;
        [self.layer addAnimation:lift forKey:@"hover"];
    }
}
-(BOOL)acceptsFirstMouse:(NSEvent *)event{return YES;}
-(void)rightMouseDown:(NSEvent *)event{showWheel();}
@end
@interface StarBarSurface : NSView
@end
@implementation StarBarSurface
-(void)drawRect:(NSRect)dirty{
    pill(self.bounds,barHeight/2,ink(0x172944));starLine(self.bounds,barHeight/2,rim());
}
@end
@interface SweetBar : NSPanel
@property(nonatomic) BOOL armed;
-(void)run:(SweetAction *)sender;
@end
@implementation SweetBar
-(instancetype)init{
    if((self=[super initWithContentRect:NSMakeRect(0,0,barWidth,barHeight) styleMask:NSWindowStyleMaskNonactivatingPanel|NSWindowStyleMaskBorderless backing:NSBackingStoreBuffered defer:NO])){
        self.releasedWhenClosed=NO;self.opaque=NO;self.backgroundColor=NSColor.clearColor;
        self.level=NSFloatingWindowLevel+2;self.hidesOnDeactivate=NO;self.hasShadow=YES;
        self.contentView=[[StarBarSurface alloc] initWithFrame:self.contentView.bounds];self.contentView.wantsLayer=YES;
        NSArray *commands=@[@"chat",@"prop:Cake",@"prop:Ball",@"dance:manual",@"countdown"];
        NSArray *names=@[@"Chat",@"Feed",@"Play",@"Dance",@"Countdown"];

        for(int i=0;i<commands.count;i++){
            SweetAction *b=[SweetAction buttonWithTitle:tr(names[i]) target:self action:@selector(run:)];
            b.frame=NSMakeRect(5+i*58,0,58,barHeight);b.tag=i;b.bordered=NO;b.wantsLayer=YES;
            b.identifier=commands[i];b.toolTip=b.title;b.accessibilityLabel=b.title;
            [self.contentView addSubview:b];
        }
    }
    return self;
}
-(void)run:(SweetAction *)sender{
    self.armed=NO;[self orderOut:nil];queue(sender.identifier);
}
@end
static SweetBar *shortcuts;
static void updateBar(NSPoint location){
    NSRect r=pet.frame;
    BOOL inside=NSPointInRect(location,r);
    if(!inside)shortcuts.armed=YES;
    if(!inside || hidden || suppressed || stageMode || modal || dragging || holding || usingProp ||
       interacting || wheel.window.visible || !pet.visible || !hasMask || (shortcuts && !shortcuts.armed)){
        if(shortcuts.visible)[shortcuts orderOut:nil];
        return;
    }
    if(!shortcuts){shortcuts=[SweetBar new];shortcuts.armed=YES;}
    NSRect target=shortcutFrame(r,pet.screen.backingScaleFactor);
    if(NSIsEmptyRect(target))return;
    if(!NSEqualSizes(shortcuts.frame.size,target.size)){
        [shortcuts setFrame:target display:NO];
        shortcuts.contentView.bounds=NSMakeRect(0,0,barWidth,barHeight);
    }else if(!NSEqualPoints(shortcuts.frame.origin,target.origin))[shortcuts setFrameOrigin:target.origin];
    NSPoint point=[shortcuts convertPointFromScreen:location];
    BOOL over=NO;
    for(SweetAction *b in shortcuts.contentView.subviews){
        NSPoint local=[b convertPoint:point fromView:nil];
        b.hot=hypot(local.x-NSMidX(b.bounds),local.y-NSMidY(b.bounds))<=actionRadius;
        over|=b.hot;
    }
    if(shortcuts.ignoresMouseEvents==over)shortcuts.ignoresMouseEvents=!over;
    if(!shortcuts.visible){
        [shortcuts orderFrontRegardless];
        for(SweetAction *b in shortcuts.contentView.subviews)bloom(b,.93,.14+.012*b.tag);
    }
}
