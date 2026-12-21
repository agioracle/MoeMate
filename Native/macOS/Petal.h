// AppKit drawing primitives shared by the wheel, sheets and speech bubbles.
static CGFloat toneHue,toneSat=1;
static NSColor *ink(int hex) {
    NSColor *base=[NSColor colorWithSRGBRed:(hex>>16)/255. green:((hex>>8)&255)/255. blue:(hex&255)/255. alpha:1];
    if(toneHue==0 && toneSat==1)return base;
    CGFloat h,s,v;[base getHue:&h saturation:&s brightness:&v alpha:NULL];
    // Keep the gold/ivory foreground legible on the night surfaces at maximum chroma.
    CGFloat ceiling=v>.94?(s<.17?.19:.42):v<.55?.84:1;
    return [NSColor colorWithHue:fmod(h+toneHue+1,1) saturation:MIN(ceiling,s*toneSat) brightness:v alpha:1];
}
static NSColor *plum(void){return ink(0x343e59);}
#include "PanelType.h"
static NSColor *tint(CGFloat amount){return [ink(0xfffbf1) blendedColorWithFraction:amount ofColor:accent()];}
static NSFont *roundFont(CGFloat size,CGFloat weight) {
    return weight<=NSFontWeightMedium?panelFont(size):[NSFont systemFontOfSize:size weight:weight];
}
static void pill(NSRect r,CGFloat radius,NSColor *color){
    [color setFill];[[NSBezierPath bezierPathWithRoundedRect:r xRadius:radius yRadius:radius] fill];
}
static void dot(CGFloat x,CGFloat y,CGFloat radius,NSColor *c){
    [c setFill];[[NSBezierPath bezierPathWithOvalInRect:NSMakeRect(x-radius,y-radius,2*radius,2*radius)] fill];
}
static void caption(NSString *s,NSRect rect,CGFloat size,NSColor *color,NSInteger alignment) {
    NSMutableParagraphStyle *style=[NSMutableParagraphStyle new];style.alignment=alignment;
    style.lineBreakMode=NSLineBreakByTruncatingTail;
    NSFont *font=panelFont(size);
    while(size>11 && [s sizeWithAttributes:@{NSFontAttributeName:font}].width>NSWidth(rect))
        font=panelFont(--size);
    [s drawInRect:rect withAttributes:@{NSFontAttributeName:font,NSForegroundColorAttributeName:color,NSParagraphStyleAttributeName:style}];
}
#include "Starglass.h"
#include "StarIcons.h"
#include "Anchoring.h"
#include "StarInteraction.h"
#include "CharmControls.h"

@interface PetalBackdrop : NSView
@property(nonatomic) BOOL compose,dialogue,hasBack;
@property(nonatomic) NSInteger symbol;
@end
@implementation PetalBackdrop
-(BOOL)mouseDownCanMoveWindow{return YES;}
-(void)drawRect:(NSRect)dirty {
    CGFloat h=NSHeight(self.bounds),w=NSWidth(self.bounds);
    BOOL tall=w==482 && h==705;
    starSurface(self.bounds,_dialogue,tall?76:50);
    if(_compose)return;
    NSString *title=[self.window.title stringByReplacingOccurrencesOfString:@"MoeMate · " withString:@""];
    CGFloat y=h-(tall?38:25);
    if(_symbol)starTitleIcon(_symbol,NSMakePoint(29,y));
    else if(!_dialogue)starDiamond(NSMakePoint(23,y),7,gold());
    CGFloat x=_dialogue?72:_symbol?51:40;
    starHeading(title,NSMakeRect(x,y-17,w-x-(tall?122:_dialogue?100:54)-(_hasBack?36:0),34),largeType?23:21);

}
@end
@interface PetalPanel : NSPanel
@property(nonatomic) NSSize design;
@property(nonatomic,weak) StarField *focusedField;
@property(nonatomic,weak) NSButton *closeButton,*backButton;
@property(nonatomic,copy) dispatch_block_t returnAction;
-(void)goBack:(id)sender;
-(void)positionBack;
-(void)fitHeight:(CGFloat)height;

@end
@implementation PetalPanel
// AppKit shares its field editor across controls. Focus can change without an edit.
-(BOOL)makeFirstResponder:(NSResponder *)responder{
    BOOL ok=[super makeFirstResponder:responder];
    if(!ok)return NO;
    NSResponder *control=self.firstResponder;
    if([control isKindOfClass:NSTextView.class])control=(id)[(NSTextView *)control delegate];
    NSView *host=[control isKindOfClass:NSTextField.class]?[(NSView *)control superview]:nil;
    StarField *field=[host isKindOfClass:StarField.class]?(id)host:nil;
    if(_focusedField!=field){
        [_focusedField end:nil];_focusedField=field;
    }
    if(field){
        [field begin:nil];
        dispatch_async(dispatch_get_main_queue(),^{
            if(self.focusedField==field && field.editor.currentEditor)[field begin:nil];
        });
    }
    return YES;
}
-(instancetype)initWithContentRect:(NSRect)r styleMask:(NSWindowStyleMask)mask backing:(NSBackingStoreType)b defer:(BOOL)d {
    r.size.height+=50;
    if((self=[super initWithContentRect:r styleMask:mask|NSWindowStyleMaskFullSizeContentView backing:b defer:d])){
        self.appearance=[NSAppearance appearanceNamed:NSAppearanceNameAqua];
        self.titlebarAppearsTransparent=YES;self.titleVisibility=NSWindowTitleHidden;
        for(NSInteger i=NSWindowCloseButton;i<=NSWindowZoomButton;i++)
            [self standardWindowButton:i].hidden=YES;
        self.design=r.size;self.movable=NO;
        self.contentView=[[PetalBackdrop alloc] initWithFrame:NSMakeRect(0,0,r.size.width,r.size.height)];
        self.contentView.wantsLayer=YES;
        self.backgroundColor=NSColor.clearColor;self.opaque=NO;
        self.contentView.layer.cornerRadius=15;self.contentView.layer.masksToBounds=YES;
        NSButton *close=[NSButton buttonWithTitle:@"" target:self action:@selector(closePanel:)];
        close.image=[NSImage imageWithSystemSymbolName:@"xmark.circle" accessibilityDescription:tr(@"Close")];
        close.frame=NSMakeRect(r.size.width-45,r.size.height-(r.size.height==705?54:41),32,32);
        close.image=[close.image imageWithSymbolConfiguration:[NSImageSymbolConfiguration configurationWithPointSize:21 weight:NSFontWeightMedium]];
        close.bordered=NO;close.contentTintColor=ivory();close.accessibilityLabel=tr(@"Close");
        _closeButton=close;[self.contentView addSubview:close];
    }
    return self;
}
-(void)positionBack {
    PetalBackdrop *surface=(id)self.contentView;
    surface.hasBack=_returnAction!=nil;
    _backButton.hidden=!surface.hasBack;
    CGFloat x=NSMinX(_closeButton.frame)-(surface.compose?70:surface.dialogue?78:36);
    _backButton.frame=NSMakeRect(x,NSMinY(_closeButton.frame),32,32);
    surface.needsDisplay=YES;
}
-(void)setReturnAction:(dispatch_block_t)action {
    _returnAction=[action copy];
    if(action && !_backButton){
        NSButton *back=[NSButton buttonWithTitle:@"" target:self action:@selector(goBack:)];
        back.image=[[NSImage imageWithSystemSymbolName:@"chevron.left" accessibilityDescription:tr(@"Back")]
            imageWithSymbolConfiguration:[NSImageSymbolConfiguration configurationWithPointSize:19 weight:NSFontWeightMedium]];
        back.bordered=NO;back.contentTintColor=ivory();back.accessibilityLabel=tr(@"Back");
        back.toolTip=[tr(@"Back") stringByAppendingString:@"  (Esc)"];
        _backButton=back;[self.contentView addSubview:back];
    }
    [self positionBack];
}
-(void)goBack:(id)sender {
    dispatch_block_t restore=_returnAction;
    [self close];
    if(restore)restore();
}
-(void)close {
    self.returnAction=nil;
    [super close];
}
// Reflow a disclosure at the current desktop scale, including narrow screens.
-(void)fitHeight:(CGFloat)height {
    self.design=NSMakeSize(_design.width,height);
    if(self.visible)dockWindow(self,_design,NO);
    [_closeButton setFrameOrigin:NSMakePoint(_design.width-45,height-41)];
    [self positionBack];
    self.contentView.needsDisplay=YES;
}
-(void)closePanel:(id)sender{[self close];}
-(void)makeKeyAndOrderFront:(id)sender{
    BOOL opening=!self.visible;
    dockWindow(self,self.design,opening);
    [super makeKeyAndOrderFront:sender];

    if(opening)starArrive(self.contentView);
}
-(void)setTitle:(NSString *)title{[super setTitle:title];self.contentView.needsDisplay=YES;}
@end
// Unity consumes one queued command per poll. Associate navigation with that
// exact queue position, never with a translated title or a time window.
typedef void (^PanelRoute)(PetalPanel *);
static NSUInteger eventIndex;
static NSMutableDictionary<NSNumber *,PanelRoute> *panelRoutes;
static PanelRoute openingRoute;
static void queueRoute(NSString *command,PanelRoute route){
    if(!panelRoutes)panelRoutes=[NSMutableDictionary new];
    panelRoutes[@(eventIndex+events.count)]=[route copy];
    queue(command);
}
static void queueChild(NSPanel *parent,NSString *command){
    __weak NSPanel *source=parent;
    queueRoute(command,^(PetalPanel *child){
        NSPanel *from=source;
        if(!from || from==child)return;
        [from orderOut:nil];
        child.returnAction=^{[source makeKeyAndOrderFront:nil];};
    });
}
static void preparePanel(NSPanel *window,NSString *command){
    PetalPanel *panel=(PetalPanel *)window;
    BOOL matching=[result isEqual:command] || ([command isEqual:@"chatSettings"] && [result hasPrefix:@"chatSettings:"]);
    if(matching && openingRoute){
        PanelRoute route=openingRoute;openingRoute=nil;
        route(panel);
    }else if(!panel.visible)panel.returnAction=nil;
}
static void petalControl(NSView *v){
    if([v isKindOfClass:NSPopUpButton.class]){
        [(NSPopUpButton *)v setBezelColor:tint(.15)];
    }else if([v isKindOfClass:NSButton.class]){
        NSButton *b=(id)v;
        if(b.bordered){
            BOOL primary=[@[@"send",@"save",@"studio",@"start",@"preview"] containsObject:b.identifier?:@""];
            b.bordered=NO;b.wantsLayer=YES;b.layer.cornerRadius=MIN(19,NSHeight(b.frame)*.5);
            b.layer.backgroundColor=(primary?ink(0x344561):ivory()).CGColor;
            b.layer.borderColor=rim().CGColor;b.layer.borderWidth=1;
            b.contentTintColor=primary?ivory():plum();
            if(primary)b.appearance=[NSAppearance appearanceNamed:NSAppearanceNameDarkAqua];
        }
    }else if([v isKindOfClass:NSSlider.class]){
        [(NSSlider *)v setTrackFillColor:accent()];
    }else if([v isKindOfClass:NSTextField.class]){
        NSTextField *field=(id)v;
        if(field.editable){
            field.bezeled=NO;field.bordered=NO;field.drawsBackground=NO;
            field.wantsLayer=YES;field.layer.cornerRadius=7;field.textColor=plum();
            field.layer.backgroundColor=tint(.05).CGColor;field.layer.borderColor=rim().CGColor;
            field.layer.borderWidth=1;field.font=roundFont(13,NSFontWeightMedium);
        }else if([field.textColor isEqual:NSColor.labelColor])field.textColor=plum();
    }else if([v isKindOfClass:NSDatePicker.class]){
        NSDatePicker *time=(id)v;time.bezeled=NO;time.bordered=NO;
        time.backgroundColor=tint(.08);time.textColor=plum();time.wantsLayer=YES;
        time.layer.cornerRadius=12;time.layer.backgroundColor=ivory().CGColor;
        time.layer.borderWidth=1;time.layer.borderColor=rim().CGColor;time.font=panelFont(16);
    }else if([v isKindOfClass:NSScrollView.class]){
        NSScrollView *s=(id)v;s.borderType=NSNoBorder;s.drawsBackground=NO;
        s.wantsLayer=YES;s.layer.cornerRadius=12;
        if([s.documentView isKindOfClass:NSTableView.class]){
            NSTableView *table=(id)s.documentView;table.backgroundColor=tint(.04);
        }else for(NSView *cell in s.documentView.subviews)petalControl(cell);
    }
}
