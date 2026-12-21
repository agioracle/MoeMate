static BOOL canAnimate(void);
// The desktop stays transparent outside the active surface.
static NSColor *gold(void){return ink(0xffde95);}
static NSColor *ivory(void){return ink(0xfff8e9);}
static NSColor *rim(void){return ink(0xcbb991);}
static NSColor *jade(void){return ink(0x387d76);}
static void starLine(NSRect box,CGFloat radius,NSColor *color){
    NSBezierPath *frame=[NSBezierPath bezierPathWithRoundedRect:NSInsetRect(box,.5,.5) xRadius:radius yRadius:radius];
    frame.lineWidth=1;[color setStroke];[frame stroke];
}
static void starDiamond(NSPoint p,CGFloat radius,NSColor *color){
    NSBezierPath *shape=[NSBezierPath bezierPath];
    for(int i=0;i<8;i++){
        CGFloat a=i*M_PI/4,r=i%2?radius*.34:radius;
        NSPoint q=NSMakePoint(p.x+cos(a)*r,p.y+sin(a)*r);
        if(i)[shape lineToPoint:q];else [shape moveToPoint:q];
    }
    [shape closePath];[color setFill];[shape fill];
}
static void starHeading(NSString *title,NSRect frame,CGFloat size){
    NSFont *face;
    do{
        face=[NSFont fontWithName:@"Songti SC Bold" size:size]?:[NSFont boldSystemFontOfSize:size];
        size--;
    }while(size>12 && [title sizeWithAttributes:@{NSFontAttributeName:face}].width>NSWidth(frame));
    NSMutableParagraphStyle *style=[NSMutableParagraphStyle new];style.lineBreakMode=NSLineBreakByTruncatingTail;
    [title drawInRect:frame withAttributes:@{NSFontAttributeName:face,NSForegroundColorAttributeName:gold(),NSParagraphStyleAttributeName:style}];
}
static void starSurface(NSRect rect,BOOL dark,CGFloat header){
    CGFloat w=NSWidth(rect),h=NSHeight(rect),edge=h-header;
    if(!dark){pill(rect,14,ink(0xf4eedf));starLine(NSInsetRect(rect,4,4),11,ink(0xd8ccb1));}
    NSRect band=dark?rect:NSMakeRect(0,edge,w,header);
    NSGradient *sky=[[NSGradient alloc] initWithStartingColor:ink(dark?0x283852:0x435475) endingColor:ink(dark?0x16213b:0x273754)];
    [sky drawInRect:band angle:-40];
    if(h>100){
        pill(NSMakeRect(dark?20:0,edge,dark?w-40:w,dark?1:2),0,[rim() colorWithAlphaComponent:dark?.55:1]);
        if(!dark)starDiamond(NSMakePoint(w/2,edge+1),7,gold());
    }
    if(h>100){
        [NSGraphicsContext saveGraphicsState];
        NSRectClip(NSMakeRect(0,edge+6,w,header-6));
        starLine(NSInsetRect(rect,6,6),10,[gold() colorWithAlphaComponent:.27]);
        [NSGraphicsContext restoreGraphicsState];
    }
    // The chat layer draws its own border to match its changing clip radius.
    if(!dark)starLine(rect,14,rim());
}
static void starArrive(NSView *view){
    if(!canAnimate())return;
    CATransition *fade=[CATransition animation];fade.type=kCATransitionFade;fade.duration=.18;
    fade.timingFunction=[CAMediaTimingFunction functionWithName:kCAMediaTimingFunctionEaseOut];
    [view.layer addAnimation:fade forKey:@"starArrival"];
}
static void starSwitch(NSPoint p,BOOL on,BOOL enabled){
    pill(NSMakeRect(p.x,p.y-10,36,20),10,enabled&&on?jade():ink(0xbdb8ad));
    dot(p.x+(on?26:10),p.y,7.5,enabled?ivory():ink(0xdedacc));
}
