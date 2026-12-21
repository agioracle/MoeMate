// A scene portrait, separate from the chat's selectable text and provider settings.
@interface Spotlight : NSView
@property(nonatomic,copy) NSString *speaker;
@property(nonatomic) BOOL waiting;
@property(nonatomic) CGFloat energy,progress;
-(void)animateReply;
@end
@implementation Spotlight
-(void)animateReply{
    if(!canAnimate())return;
    self.wantsLayer=YES;
    CAKeyframeAnimation *lift=[CAKeyframeAnimation animationWithKeyPath:@"transform.translation.y"];
    lift.values=@[@0,@5,@0];lift.duration=.34;
    [self.layer addAnimation:lift forKey:@"nod"];
}
-(void)setWaiting:(BOOL)waiting {
    if(waiting==_waiting)return;
    _waiting=waiting;self.needsDisplay=YES;
    if(!waiting)[self.layer removeAnimationForKey:@"thinking"];
    else if(canAnimate()){
        self.wantsLayer=YES;
        CABasicAnimation *pulse=[CABasicAnimation animationWithKeyPath:@"opacity"];
        pulse.fromValue=@1;pulse.toValue=@.68;pulse.duration=.7;pulse.autoreverses=YES;pulse.repeatCount=HUGE_VALF;
        [self.layer addAnimation:pulse forKey:@"thinking"];
    }
}
-(void)drawRect:(NSRect)dirty{
    dot(22,22,22,gold());dot(22,22,21,ink(0x526584));
    [NSGraphicsContext saveGraphicsState];
    [[NSBezierPath bezierPathWithOvalInRect:NSInsetRect(self.bounds,1,1)] addClip];
    paintPortrait(self.bounds);[NSGraphicsContext restoreGraphicsState];
    if(_progress>0) pill(NSMakeRect(0,0,44*_progress,2+2*_energy),1,gold());
}
@end
