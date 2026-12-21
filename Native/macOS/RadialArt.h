
static NSPoint ringHead={.5,.5};

static CGFloat smoothStepAtRate(CGFloat fraction,double seconds){
    return 1-pow(1-fraction,60*MIN(.12,MAX(0,seconds)));
}
// Undo the perspective divide before mapping a pointer to a sector.
static NSPoint ringLocal(NSPoint p,CATransform3D m){
    CGFloat x=p.x-150,y=p.y-150;
    CGFloat a=m.m11-x*m.m14,b=m.m21-x*m.m24,c=m.m12-y*m.m14,d=m.m22-y*m.m24;
    CGFloat det=a*d-b*c;
    if(fabs(det)<.00001)return NSMakePoint(150,150);
    return NSMakePoint(150+(d*x-b*y)/det,150+(a*y-c*x)/det);
}
@interface RingFace : NSView
@property(nonatomic) NSInteger selectedSlot;
@property(nonatomic) CGFloat indicator,alpha,spread;
@property(nonatomic) CATransform3D projection;
@end
@implementation RingFace
-(BOOL)isFlipped{return YES;}
-(void)drawRect:(NSRect)dirty{
    if(!self.subviews.count)return;
    NSPoint c=NSMakePoint(150,150);
    CGFloat step=360./self.subviews.count;
    NSGradient *base=[[NSGradient alloc] initWithStartingColor:ink(0x354b68) endingColor:ink(0x16213b)];
    NSGradient *focus=[[NSGradient alloc] initWithStartingColor:ink(0xfff6d3) endingColor:ink(0xe8bc70)];
    for(NSView *button in self.subviews){
        NSInteger i=[self.subviews indexOfObjectIdenticalTo:button];
        CGFloat a=i*step-90+.65,b=a+step-1.3;
        NSBezierPath *wedge=[NSBezierPath bezierPath];
        [wedge appendBezierPathWithArcWithCenter:c radius:145 startAngle:a endAngle:b];
        [wedge appendBezierPathWithArcWithCenter:c radius:91 startAngle:b endAngle:a clockwise:YES];
        [wedge closePath];
        BOOL selected=i==_selectedSlot;
        [(selected?focus:base) drawInBezierPath:wedge angle:90];
        [[rim() colorWithAlphaComponent:.75] setStroke];wedge.lineWidth=.9;[wedge stroke];
        CGFloat t=i*step*M_PI/180;
        for(int r=86;r<=144;r+=58)starDiamond(NSMakePoint(150+r*sin(t),150-r*cos(t)),5,gold());
    }
    for(int r=86;r<=149;r+=63){
        NSBezierPath *rail=[NSBezierPath bezierPathWithOvalInRect:NSInsetRect(self.bounds,150-r,150-r)];
        [gold() setStroke];rail.lineWidth=.9;[rail stroke];
    }
    if(_alpha>.01 && _spread>.01){
        NSBezierPath *trace=[NSBezierPath bezierPath];
        [trace appendBezierPathWithArcWithCenter:c radius:148 startAngle:_indicator-90-step*_spread*.42 endAngle:_indicator-90+step*_spread*.42];
        [[gold() colorWithAlphaComponent:_alpha] setStroke];trace.lineWidth=3;[trace stroke];
    }
}
@end
