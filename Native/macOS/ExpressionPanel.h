// Only release changes go to Unity, so moving a slider doesn't rewrite the
// profile or rebuild the status menu for every mouse event.
static NSPanel *expressionPanel;
@interface ExpressionTile : StarButton
@end
@implementation ExpressionTile
-(void)drawRect:(NSRect)dirty{
    NSRect r=NSInsetRect(self.bounds,1,1);
    BOOL hot=self.hovered || self.highlighted || self.window.firstResponder==self;
    pill(r,11,hot?ink(0xffe8b9):ivory());starLine(r,11,hot?accent():rim());
    if(!self.tag){
        [NSGraphicsContext saveGraphicsState];
        NSAffineTransform *pose=[NSAffineTransform transform];
        [pose translateXBy:NSMidX(r)-14 yBy:10];[pose scaleBy:28./24];[pose concat];
        starIcon(8,plum());[NSGraphicsContext restoreGraphicsState];
    }else{
        NSImage *mark=[NSImage imageWithSystemSymbolName:self.tag==1?@"heart":@"moon.stars" accessibilityDescription:self.title];
        [NSGraphicsContext saveGraphicsState];
        NSRect icon=NSMakeRect(NSMidX(r)-14,10,28,28);
        CGContextRef c=NSGraphicsContext.currentContext.CGContext;
        CGContextBeginTransparencyLayer(c,NULL);
        [mark drawInRect:icon fromRect:NSZeroRect operation:NSCompositingOperationSourceOver fraction:1 respectFlipped:YES hints:nil];
        [plum() setFill];NSRectFillUsingOperation(icon,NSCompositingOperationSourceIn);
        CGContextEndTransparencyLayer(c);
        [NSGraphicsContext restoreGraphicsState];
    }
    caption(self.title,NSMakeRect(5,45,NSWidth(r)-8,22),largeType?15:14,plum(),NSTextAlignmentCenter);
}
@end
static NSString *expressionName(NSString *key){
    NSDictionary *names=@{@"joy":@"Happy",@"happy":@"Happy",@"angry":@"Angry",@"sorrow":@"Sad",
        @"sad":@"Sad",@"blink":@"Blink",@"surprised":@"Surprised",@"neutral":@"Calm"};
    NSString *name=names[key.lowercaseString];
    return name?tr(name):key;
}
static BOOL showAllExpressions;
@interface ExpressionControls : NSObject
@property(nonatomic,strong) NSArray *rows;
@property(nonatomic,weak) NSScrollView *scroll;
@property(nonatomic,weak) NSButton *more;
@end
@implementation ExpressionControls
-(void)toggle:(NSButton *)button {
    showAllExpressions=!showAllExpressions;
    [self arrange];
    starDissolve(_scroll);
}
-(void)arrange {
    NSView *body=_scroll.documentView;
    NSMutableArray *visible=[NSMutableArray new];
    NSInteger commonCount=0;
    for(NSView *v in body.subviews)if([v isKindOfClass:NSSlider.class]){
        NSSlider *s=(id)v;
        BOOL common=[@[@"joy",@"happy",@"angry",@"sorrow",@"sad",@"blink",@"surprised",@"neutral"] containsObject:s.identifier.lowercaseString];
        if(common)commonCount++;
        NSView *label=[body viewWithTag:s.tag+1000];
        s.hidden=label.hidden=!showAllExpressions && !common;
        if(!s.hidden)[visible addObject:s];
    }
    if(!visible.count && _rows.count){showAllExpressions=YES;[self arrange];return;}
    _more.hidden=!commonCount || commonCount==_rows.count;
    disclosureTitle(_more,@"All expressions",showAllExpressions);
    CGFloat content=visible.count*59+60,height=MIN(444,content);
    [body setFrameSize:NSMakeSize(414,content)];
    [_scroll setFrameSize:NSMakeSize(438,height)];
    CGFloat y=content;
    for(NSSlider *s in visible){
        y-=59;[s setFrameOrigin:NSMakePoint(9,y+9.5)];
        [[body viewWithTag:s.tag+1000] setFrameOrigin:NSMakePoint(9,y+32)];
    }
    [_more setFrameOrigin:NSMakePoint(35,height+36)];
    for(NSView *v in expressionPanel.contentView.subviews)
        if([v isKindOfClass:ExpressionTile.class])[v setFrameOrigin:NSMakePoint(NSMinX(v.frame),height+(_more.hidden?37:82))];
    [(PetalPanel *)expressionPanel fitHeight:height+(_more.hidden?179:224)];
    [body scrollPoint:NSMakePoint(0,content-height)];
}
-(void)changed:(NSSlider *)slider {
    slider.integerValue=lround(slider.doubleValue);
    NSTextField *text=(NSTextField *)[slider.superview viewWithTag:slider.tag+1000];
    text.attributedStringValue=panelString([NSString stringWithFormat:@"%@ (%ld)",expressionName(slider.identifier),(long)slider.integerValue],largeType?17:14.8,.7,370,plum());
    queue([NSString stringWithFormat:@"face:%ld:%@",(long)slider.integerValue,slider.identifier]);
}
-(void)slot:(NSButton *)button { queue(button.identifier); }
@end
static ExpressionControls *controls;
void MMExpressions(const char *json,int refresh) {
    mainCall(^{
        if(refresh && !expressionPanel.visible)return;
        dispatch_block_t previous=refresh?[(PetalPanel *)expressionPanel returnAction]:nil;
        [expressionPanel close]; expressionPanel=nil;
        if(!json)return;
        NSArray *rows=[NSJSONSerialization JSONObjectWithData:[NSData dataWithBytes:json length:strlen(json)] options:0 error:nil];
        if(!rows.count)return;
        if(!controls)controls=[ExpressionControls new];
        if(!refresh)showAllExpressions=NO;
        controls.rows=rows;
        CGFloat height=444;
        rows=[rows sortedArrayUsingComparator:^NSComparisonResult(NSDictionary *a,NSDictionary *b){
            return [a[@"id"] localizedStandardCompare:b[@"id"]];
        }];
        expressionPanel=[[PetalPanel alloc] initWithContentRect:NSMakeRect(0,0,482,655)
            styleMask:NSWindowStyleMaskTitled|NSWindowStyleMaskClosable backing:NSBackingStoreBuffered defer:NO];
    ((PetalBackdrop *)expressionPanel.contentView).symbol=8;
        expressionPanel.releasedWhenClosed=NO;
        expressionPanel.title=[@"MoeMate · " stringByAppendingString:tr(@"Blend Shapes")];
        expressionPanel.hidesOnDeactivate=NO;
        expressionPanel.level=NSFloatingWindowLevel+1;
        NSScrollView *scroll=[[NSScrollView alloc] initWithFrame:NSMakeRect(40,24,438,height)];
        scroll.hasVerticalScroller=YES;
        NSView *body=[[NSView alloc] initWithFrame:NSMakeRect(0,0,414,MAX(height,rows.count*59+60))];
        for(NSInteger i=0;i<3;i++){
            NSString *name=tr(@[@"Reset",@"Smile",@"Sleep"][i]);
            ExpressionTile *tile=[ExpressionTile buttonWithTitle:name target:controls action:@selector(slot:)];
            tile.frame=NSMakeRect(35+139*i,543,132,74);tile.tag=i;tile.bordered=NO;tile.wantsLayer=YES;
            tile.identifier=@[@"neutral",@"smile",@"sleep"][i];
            tile.accessibilityLabel=tile.toolTip=i?name:tr(@"Reset expressions");
            [expressionPanel.contentView addSubview:tile];
        }
        CGFloat y=NSHeight(body.bounds)-59;NSInteger index=1;
        for(NSDictionary *row in rows) {
            NSString *key=row[@"id"];
            NSTextField *title=[NSTextField labelWithString:[NSString stringWithFormat:@"%@ (%ld)",expressionName(key),lround([row[@"value"] doubleValue]*100)]];
            title.frame=NSMakeRect(9,y+32,380,23);title.tag=1000+index;
            title.toolTip=key;title.attributedStringValue=panelString(title.stringValue,largeType?17:14.8,.7,370,plum());
            [body addSubview:title];
            NSSlider *slider=[CharmSlider sliderWithValue:[row[@"value"] doubleValue]*100 minValue:0 maxValue:100 target:controls action:@selector(changed:)];
            slider.frame=NSMakeRect(9,y+9.5,375,23);slider.tag=index++;
            slider.identifier=key; slider.continuous=NO;
            slider.accessibilityLabel=expressionName(key);
            [body addSubview:slider];
            y-=59;
        }
        scroll.documentView=body;
        [expressionPanel.contentView addSubview:scroll];
        [body scrollPoint:NSMakePoint(0,MAX(0,NSHeight(body.bounds)-height))];
        for(int i=0;i<6;i++) {
            NSButton *b=[StarButton buttonWithTitle:[NSString stringWithFormat:@"%@ %d",tr(i%2?@"Use":@"Save"),1+i/2] target:controls action:@selector(slot:)];
            b.identifier=[NSString stringWithFormat:@"%@:%d",i%2?@"recall":@"store",1+i/2];
            b.frame=NSMakeRect(9+66*i,8,63,33);
            b.controlSize=NSControlSizeSmall;
            [body addSubview:b];
        }
        NSButton *more=[StarButton buttonWithTitle:@"" target:controls action:@selector(toggle:)];
        more.frame=NSMakeRect(35,0,409,32);
        [expressionPanel.contentView addSubview:more];
        controls.more=more;controls.scroll=scroll;
        decorate(expressionPanel);
        [controls arrange];
        [NSApp activateIgnoringOtherApps:YES];
        if(refresh)[(PetalPanel *)expressionPanel setReturnAction:previous];
        else preparePanel(expressionPanel,@"editor");
        [expressionPanel makeKeyAndOrderFront:nil];
    });
}
