// Main scene proportions at 1898 backing pixels. Smaller visible frames use dockWindow.
@interface MenuSurface : NSView
@property(nonatomic) NSInteger symbol;
@end
@implementation MenuSurface
-(void)drawRect:(NSRect)dirty {
    starSurface(self.bounds,NO,76);
    if(_symbol)starTitleIcon(_symbol,NSMakePoint(30,NSHeight(self.bounds)-38));
}
@end
static void menuText(NSView *body,NSString *title,NSRect frame,CGFloat size,CGFloat tracking){
    NSTextField *label=[NSTextField labelWithString:@""];
    label.frame=frame;label.toolTip=title;
    NSString *text=size>18?[@"✦  " stringByAppendingString:title]:title;
    label.attributedStringValue=panelString(text,size,tracking,NSWidth(frame)-4,size>18?accent():plum());
    [body addSubview:label];
}
static void menuBlock(NSView *body,CGFloat y,CGFloat height){
    NSView *box=[[NSView alloc] initWithFrame:NSMakeRect(0,y,430,height)];
    box.wantsLayer=YES;box.layer.cornerRadius=12;
    box.layer.backgroundColor=[ivory() colorWithAlphaComponent:.68].CGColor;
    [body addSubview:box positioned:NSWindowBelow relativeTo:nil];
}
static NSMenuItem *menuSource(NSMenu *tree,NSString *identifier){
    for(NSMenuItem *item in tree.itemArray){
        if([item.identifier isEqual:identifier])return item;
        if(item.submenu){
            NSMenuItem *match=menuSource(item.submenu,identifier);
            if(match)return match;
        }
    }
    return nil;
}
