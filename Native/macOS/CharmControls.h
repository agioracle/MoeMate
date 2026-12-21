// Preserve AppKit tracking, accessibility, keyboard bindings and selected item IDs.
@interface CharmToggle : NSButton
@property(nonatomic) BOOL trailing;
@end
@implementation CharmToggle
-(void)setState:(NSControlStateValue)state{
    if(self.state!=state)starDissolve(self);
    [super setState:state];
}
-(void)viewDidMoveToWindow{
    [super viewDidMoveToWindow];self.wantsLayer=YES;self.focusRingType=NSFocusRingTypeNone;
}
-(BOOL)becomeFirstResponder{BOOL ok=[super becomeFirstResponder];self.needsDisplay=YES;return ok;}
-(BOOL)resignFirstResponder{BOOL ok=[super resignFirstResponder];self.needsDisplay=YES;return ok;}
-(void)drawRect:(NSRect)dirty{
    CGFloat y=NSMidY(self.bounds);BOOL on=self.state==NSControlStateValueOn;
    CGFloat x=_trailing?NSWidth(self.bounds)-38:0;
    if(_trailing){
        pill(NSMakeRect(0,NSHeight(self.bounds)-1,NSWidth(self.bounds),.5),0,ink(0xe6ddc9));
        if(self.highlighted)pill(self.bounds,9,ink(0xffedc9));
    }
    starSwitch(NSMakePoint(x,y),on,self.enabled);
    if(self.window.firstResponder==self)starLine(NSMakeRect(x,y-11,37,22),11,accent());
    if(self.title.length)caption(self.title,NSMakeRect(_trailing?0:44,y-10,NSWidth(self.bounds)-44,22),largeType?15:13,self.enabled?plum():NSColor.secondaryLabelColor,NSTextAlignmentLeft);
}
@end
@interface CharmChoice : NSPopUpButton
@end
@implementation CharmChoice
-(void)viewDidMoveToWindow{[super viewDidMoveToWindow];self.focusRingType=NSFocusRingTypeNone;}
-(void)drawRect:(NSRect)dirty{
    NSRect r=NSInsetRect(self.bounds,1,1);
    pill(r,NSHeight(r)/2,self.highlighted?gold():ivory());starLine(r,NSHeight(r)/2,self.window.firstResponder==self?jade():rim());
    CGFloat w=NSWidth(r),y=NSMidY(r);
    NSColor *fg=self.enabled?accent():ink(0x817c70);
    caption(self.titleOfSelectedItem?:@"",NSMakeRect(10,y-9,w-33,23),largeType?15:13,self.enabled?plum():fg,NSTextAlignmentLeft);

    NSBezierPath *v=[NSBezierPath bezierPath];[v moveToPoint:NSMakePoint(w-20,y-2)];
    [v lineToPoint:NSMakePoint(w-15,y+3)];[v lineToPoint:NSMakePoint(w-10,y-2)];
    [fg setStroke];v.lineWidth=1.8;v.lineJoinStyle=NSLineJoinStyleRound;[v stroke];
}
@end
@interface CharmSlideCell : NSSliderCell
@end
@implementation CharmSlideCell
-(void)drawBarInside:(NSRect)r flipped:(BOOL)flipped{
    NSRect knob=[self knobRectFlipped:flipped];CGFloat x=NSMidX(knob);
    NSRect rail=NSMakeRect(NSMinX(r),NSMidY(knob)-2.5,NSWidth(r),5);
    pill(NSInsetRect(rail,-1,-1),3.5,ink(0xeee6d6));pill(rail,2.5,ink(0xcac4b7));rail.size.width=MAX(0,x-NSMinX(r));pill(rail,2.5,jade());
}
-(void)drawKnob:(NSRect)r{
    CGFloat x=NSMidX(r),y=NSMidY(r);
    dot(x,y,self.highlighted?7.5:6.5,jade());
}
@end
@interface CharmSlider : NSSlider
@end
@implementation CharmSlider
+(Class)cellClass{return CharmSlideCell.class;}
@end
@interface CharmTabs : NSSegmentedControl
@end
@implementation CharmTabs
-(void)viewDidMoveToWindow{
    [super viewDidMoveToWindow];self.wantsLayer=YES;self.focusRingType=NSFocusRingTypeNone;
}
-(BOOL)becomeFirstResponder{BOOL ok=[super becomeFirstResponder];self.needsDisplay=YES;return ok;}
-(BOOL)resignFirstResponder{BOOL ok=[super resignFirstResponder];self.needsDisplay=YES;return ok;}
-(void)setSelectedSegment:(NSInteger)index{
    if(self.selectedSegment!=index)starDissolve(self);
    [super setSelectedSegment:index];
}
-(void)drawRect:(NSRect)dirty{
    pill(self.bounds,NSHeight(self.bounds)/2,ink(0xdfd9ca));
    for(NSInteger i=0;i<self.segmentCount;i++){
        CGFloat width=NSWidth(self.bounds)/self.segmentCount;
        NSRect box=NSMakeRect(i*width+2,2,width-4,NSHeight(self.bounds)-4);
        BOOL selected=[self isSelectedForSegment:i];
        if(selected)pill(box,NSHeight(box)/2,ink(0x344561));
        if(selected && self.window.firstResponder==self)starLine(NSInsetRect(box,1,1),NSHeight(box)/2-1,gold());
        caption([self labelForSegment:i],NSMakeRect(NSMinX(box)+2,NSMidY(box)-10,NSWidth(box)-4,23),
            largeType?15:13,selected?NSColor.whiteColor:plum(),NSTextAlignmentCenter);
    }
}
-(void)setFrameSize:(NSSize)size{
    [super setFrameSize:size];
    if(self.segmentCount>0)for(NSInteger i=0;i<self.segmentCount;i++)
        [self setWidth:MAX(1,(size.width-4)/self.segmentCount) forSegment:i];
}
@end
