// A shortcut keeps the original command or submenu so selection survives menu refreshes.
@interface SettingsTile : WheelButton
@property(nonatomic) NSInteger symbol;
@end
@implementation SettingsTile
-(void)drawRect:(NSRect)dirty {
    BOOL hot=self.selected || self.highlighted;
    NSRect box=NSInsetRect(self.bounds,1,self.highlighted?3:1);
    CGFloat y=NSMidY(box),w=NSWidth(self.bounds);
    pill(box,13,self.highlighted?ink(0xffdb94):hot?ink(0xffedc9):ivory());
    starLine(box,13,hot?accent():ink(0xdcd0b7));
    NSPoint center=NSMakePoint(32,y);
    dot(center.x,y,20,hot?accent():ink(0x374965));
    starLine(NSMakeRect(9,y-23,46,46),23,hot?accent():rim());
    [NSGraphicsContext saveGraphicsState];
    NSAffineTransform *icon=[NSAffineTransform transform];
    [icon translateXBy:20 yBy:y-12];[icon concat];
    starIcon(_symbol,gold());
    [NSGraphicsContext restoreGraphicsState];
    BOOL value=self.summary.length>0;
    caption(self.title,NSMakeRect(63,y-(value?22:11),w-85,23),largeType?16:15,plum(),NSTextAlignmentLeft);
    if(value)caption(self.summary,NSMakeRect(63,y+3,w-85,20),largeType?14:13,accent(),NSTextAlignmentLeft);
    CGFloat x=w-(hot?13:16);
    NSBezierPath *arrow=[NSBezierPath bezierPath];
    [arrow moveToPoint:NSMakePoint(x-3,y-4)];[arrow lineToPoint:NSMakePoint(x+1,y)];
    [arrow lineToPoint:NSMakePoint(x-3,y+4)];
    arrow.lineCapStyle=NSLineCapStyleRound;arrow.lineJoinStyle=NSLineJoinStyleRound;
    arrow.lineWidth=1.6;[accent() setStroke];[arrow stroke];
}
@end

@interface FrameChoice : WheelButton
@end
@implementation FrameChoice
-(void)drawRect:(NSRect)dirty {
    BOOL active=self.row.state==NSControlStateValueOn;
    BOOL hot=self.selected || self.highlighted;
    NSRect r=NSInsetRect(self.bounds,2,2);
    pill(r,16,active?ink(0x344561):hot?ink(0xffedc9):ivory());
    starLine(r,16,hot?accent():rim());
    caption(self.title,NSInsetRect(r,4,6),largeType?16:15,active?ivory():plum(),NSTextAlignmentCenter);
}
@end

@interface AvatarCard : WheelButton
@property(nonatomic,strong) AvatarMedallion *portrait;
@end
@implementation AvatarCard
-(void)setSelected:(BOOL)value {
    if(value==self.selected)return;
    [super setSelected:value];
    if(value && self.enabled)bloom(_portrait,.96,.21);
}
-(void)drawRect:(NSRect)dirty{
    BOOL active=self.row.state==NSControlStateValueOn,hot=self.enabled && (self.selected || self.highlighted);
    NSRect r=NSInsetRect(self.bounds,2,self.highlighted?4:2);
    CGFloat w=NSWidth(self.bounds);
    NSColor *edge=active?gold():hot?accent():rim();
    NSColor *base=active?ink(0x304567):hot?ink(0xffebbf):ivory();
    pill(r,17,base);
    [NSGraphicsContext saveGraphicsState];
    [[NSBezierPath bezierPathWithRoundedRect:r xRadius:17 yRadius:17] addClip];
    NSGradient *light=[[NSGradient alloc] initWithStartingColor:active?ink(0x526b94):hot?ink(0xf7d69b):ink(0xe1e5ee) endingColor:base];
    [light drawInRect:NSMakeRect(2,2,w-4,138) angle:90];
    starLine(NSMakeRect(w/2-67,3,134,134),67,[edge colorWithAlphaComponent:.45]);
    for(int side=-1;side<=1;side+=2){
        starDiamond(NSMakePoint(w/2+side*77,69),hot?6:4,edge);
        dot(w/2+side*87,69,1.4,edge);
    }
    [NSGraphicsContext restoreGraphicsState];
    starLine(r,17,edge);
    if(active || hot)starLine(NSInsetRect(r,4,4),13,edge);
    if(active){
        dot(w-24,24,11,gold());
        caption(@"✓",NSMakeRect(w-34,14,20,22),15,plum(),NSTextAlignmentCenter);
    }
    if(!self.enabled && !active)pill(r,17,[ivory() colorWithAlphaComponent:.45]);
    caption(self.title,NSMakeRect(12,137,w-24,25),largeType?18:17,active?ivory():plum(),NSTextAlignmentCenter);
    if(active)pill(NSMakeRect(w/2-52,161,104,24),12,ink(0x243554));
    caption(self.summary,NSMakeRect(12,164,w-24,22),largeType?14:13,active?gold():accent(),NSTextAlignmentCenter);
}
@end
@interface LibraryProfile : WheelButton
@end
@implementation LibraryProfile
-(void)drawRect:(NSRect)dirty{
    BOOL remove=[self.row.representedObject hasPrefix:@"remove:"];
    BOOL hot=self.selected || self.highlighted;
    NSRect box=NSInsetRect(self.bounds,1,self.highlighted?5:2);
    if(remove || hot)pill(box,13,remove?(hot?ink(0x963f43):ink(0xa74e50)):ink(0xffedc9));
    if(remove)caption(self.title,NSMakeRect(8,11,394,24),16,ivory(),NSTextAlignmentCenter);
    else{
        caption(self.title,NSMakeRect(55,11,322,24),largeType?16:15,plum(),NSTextAlignmentLeft);
        caption(@"›",NSMakeRect(380,7,22,28),21,accent(),NSTextAlignmentCenter);
    }
}
@end
@interface LibraryAction : WheelButton
@end
@implementation LibraryAction
-(void)drawRect:(NSRect)dirty{
    BOOL primary=self.tag==0;
    NSColor *fg=primary?ivory():plum();
    pill(self.bounds,19,primary?(self.selected?ink(0x526b94):ink(0x344561)):self.selected?ink(0xffe8b9):ivory());
    starLine(self.bounds,19,self.selected?accent():rim());
    if(self.highlighted)pill(self.bounds,19,[gold() colorWithAlphaComponent:.28]);
    caption(self.title,NSMakeRect(7,9,NSWidth(self.bounds)-14,23),largeType?16:14,fg,NSTextAlignmentCenter);
}
@end
