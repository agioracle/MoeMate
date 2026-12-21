// Keep editing and accessibility on the original AppKit controls. The surrounding
// view owns the focus outline, so the clip, text insets and caret stay independent.
@interface StarField : NSView
@property(nonatomic,weak) NSTextField *editor;
@property(nonatomic) BOOL dark;
@property(nonatomic,weak) NSTextView *active;
@property(nonatomic,copy) NSDictionary *previousSelection;
@property(nonatomic,strong) NSColor *previousCaret;
-(void)bind:(NSTextField *)editor dark:(BOOL)dark;
-(void)begin:(NSNotification *)note;
-(void)end:(NSNotification *)note;
@end
@implementation StarField
-(void)bind:(NSTextField *)editor dark:(BOOL)dark{
    _editor=editor;_dark=dark;
    editor.focusRingType=NSFocusRingTypeNone;
    self.wantsLayer=YES;
    self.layer.backgroundColor=(dark?ink(0x12223e):ink(0xfffbf2)).CGColor;
    self.layer.borderWidth=1;self.layer.borderColor=rim().CGColor;
    self.layer.cornerRadius=MIN(17,NSHeight(self.bounds)*.48);
    NSNotificationCenter *center=NSNotificationCenter.defaultCenter;
    [center addObserver:self selector:@selector(selection:) name:NSTextViewDidChangeSelectionNotification object:nil];
    [center addObserver:self selector:@selector(begin:) name:NSControlTextDidBeginEditingNotification object:editor];
    [center addObserver:self selector:@selector(end:) name:NSControlTextDidEndEditingNotification object:editor];
}
-(void)selection:(NSNotification *)note{
    // AppKit can reconfigure a field editor after selectText:, without an edit.
    if(!self.window || self.window.firstResponder!=note.object || note.object!=_editor.currentEditor)return;
    NSTextView *view=note.object;
    if(_active==view && [view.selectedTextAttributes[NSBackgroundColorAttributeName] isEqual:gold()])return;
    dispatch_async(dispatch_get_main_queue(),^{
        if(self.editor.currentEditor==view && self.window.firstResponder==view)[self begin:nil];
    });
}
-(void)begin:(NSNotification *)notification{
    NSTextView *view=(id)_editor.currentEditor;
    if(![view isKindOfClass:NSTextView.class])return;
    if(_active!=view){
        _active=view;_previousSelection=view.selectedTextAttributes;_previousCaret=view.insertionPointColor;
    }
    if(![view.selectedTextAttributes[NSBackgroundColorAttributeName] isEqual:gold()])
        view.selectedTextAttributes=@{NSForegroundColorAttributeName:plum(),NSBackgroundColorAttributeName:gold()};
    view.insertionPointColor=_dark?gold():jade();
    [self focus:YES];
}
-(void)end:(NSNotification *)notification{
    if(_active && _previousSelection)_active.selectedTextAttributes=_previousSelection;
    if(_active && _previousCaret)_active.insertionPointColor=_previousCaret;
    _active=nil;_previousSelection=nil;_previousCaret=nil;
    [self focus:NO];
}
-(void)focus:(BOOL)focused{
    CGColorRef old=self.layer.borderColor;
    CGColorRef next=(focused?(_dark?gold():jade()):rim()).CGColor;
    if(canAnimate() && self.window.visible){
        CABasicAnimation *a=[CABasicAnimation animationWithKeyPath:@"borderColor"];
        a.fromValue=(__bridge id)old;a.toValue=(__bridge id)next;a.duration=.14;
        [self.layer addAnimation:a forKey:@"focus"];
    }
    self.layer.borderColor=next;self.layer.borderWidth=focused?1.7:1;
}
-(void)mouseDown:(NSEvent *)event{[self.window makeFirstResponder:_editor];}
@end

static void starDissolve(NSView *view);
// Hover uses a single tracking area per button. No display timer is needed.
@interface StarButton : NSButton
@property(nonatomic) BOOL hovered;
@end
@implementation StarButton
-(void)updateTrackingAreas{
    [super updateTrackingAreas];
    for(NSTrackingArea *area in self.trackingAreas)if(area.owner==self)[self removeTrackingArea:area];
    [self addTrackingArea:[[NSTrackingArea alloc] initWithRect:NSZeroRect options:NSTrackingMouseEnteredAndExited|NSTrackingInVisibleRect|NSTrackingActiveAlways owner:self userInfo:nil]];
}
-(void)mouseEntered:(NSEvent *)event{self.hovered=YES;}
-(void)mouseExited:(NSEvent *)event{self.hovered=NO;}
-(void)viewDidHide{[super viewDidHide];self.hovered=NO;}
-(void)setHovered:(BOOL)hot{
    if(_hovered==hot)return;
    if(self.enabled)starDissolve(self);
    _hovered=hot;self.needsDisplay=YES;
}
-(void)drawRect:(NSRect)dirty{
    if(self.enabled && (_hovered || self.highlighted)){
        CGFloat r=self.layer.cornerRadius;
        pill(self.bounds,r,[gold() colorWithAlphaComponent:self.highlighted?.32:.14]);
        starLine(self.bounds,r,ink(0xd7a453));
    }
    [super drawRect:dirty];
}
@end
static void starDissolve(NSView *view){
    if(!canAnimate() || !view.window.visible || view.hiddenOrHasHiddenAncestor)return;
    CATransition *change=[CATransition animation];change.type=kCATransitionFade;
    change.duration=.14;change.timingFunction=[CAMediaTimingFunction functionWithName:kCAMediaTimingFunctionEaseOut];
    [view.layer addAnimation:change forKey:@"starSelection"];
}
