// Never use the translated display name as a command or user asset identifier.
static NSDictionary *strings;
static int accentIndex;
static BOOL largeType;
static NSString *tr(NSString *key) {
    if(!key.length)return key?:@"";
    if(strings[key])return strings[key];
    NSRange gap=[key rangeOfString:@"    "];
    if(gap.location!=NSNotFound) {
        NSString *base=[key substringToIndex:gap.location];
        if(strings[base])return [strings[base] stringByAppendingString:[key substringFromIndex:gap.location]];
    }
    return key;
}
static NSColor *ink(int hex);
static NSColor *accent(void){
    return ink(accentIndex==1?0x176563:accentIndex==2?0x9a521d:0x805c2b);
}
#include "Petal.h"
static void fitControl(NSControl *control,NSString *full) {
    control.toolTip=full;
    control.accessibilityLabel=full;
    control.font=panelFont(largeType?16:13);
    while(control.font.pointSize>11 && MAX(control.cell.cellSize.width,control.fittingSize.width)>NSWidth(control.bounds)+1)
        control.font=panelFont(control.font.pointSize-1);
}
static void disclosureTitle(NSButton *button,NSString *name,BOOL expanded){
    button.title=[(expanded?@"▴  ":@"▾  ") stringByAppendingString:tr(name)];
    fitControl(button,button.title);
    button.accessibilityLabel=tr(name);
    button.accessibilityValue=@(expanded);
}
static void decorate(NSPanel *panel) {

    for(NSView *v in panel.contentView.subviews) {
        petalControl(v);
        if([v isKindOfClass:NSPopUpButton.class]){
            NSPopUpButton *p=(id)v;
            for(NSMenuItem *i in p.itemArray)i.title=tr(i.title);
            [p synchronizeTitleAndSelectedItem];
            p.font=[NSFont systemFontOfSize:largeType?14:12];
        } else if([v isKindOfClass:NSButton.class]){
            NSButton *b=(id)v;
            b.title=tr(b.title);fitControl(b,b.title);
        } else if([v isKindOfClass:NSTextField.class]){
            NSTextField *l=(id)v;
            if(l.stringValue.length){l.stringValue=tr(l.stringValue);fitControl(l,l.stringValue);}
        }
    }
}

// Keep the same editors and values alive across disclosure changes.
@interface StarDisclosure : StarButton
@property(nonatomic,weak) PetalPanel *panel;
@property(nonatomic,copy) NSArray<NSView *> *details,*above;
@property(nonatomic,copy) NSString *name;
@property(nonatomic) CGFloat delta;
@property(nonatomic) BOOL expanded;
-(void)foldPanel:(NSPanel *)panel title:(NSString *)title height:(CGFloat)delta
          details:(NSArray *)details above:(NSArray *)above;
@end
@implementation StarDisclosure
-(void)foldPanel:(NSPanel *)panel title:(NSString *)title height:(CGFloat)delta
          details:(NSArray *)details above:(NSArray *)above {
    _panel=(PetalPanel *)panel;_name=title;_delta=delta;
    _details=details;_above=above;_expanded=YES;
    self.target=self;self.action=@selector(toggle:);
    [panel.contentView addSubview:self];petalControl(self);[self toggle:nil];
}
-(void)toggle:(id)sender {
    _expanded=!_expanded;
    CGFloat dy=_expanded?_delta:-_delta;
    for(NSView *view in _details)view.hidden=!_expanded;
    for(NSView *view in _above)[view setFrameOrigin:NSMakePoint(NSMinX(view.frame),NSMinY(view.frame)+dy)];
    [self setFrameOrigin:NSMakePoint(NSMinX(self.frame),NSMinY(self.frame)+dy)];
    disclosureTitle(self,_name,_expanded);
    [_panel fitHeight:_panel.design.height+dy];
    [_panel recalculateKeyViewLoop];
    if(sender)starDissolve(_panel.contentView);
}
@end
