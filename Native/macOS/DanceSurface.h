// Search and transport share the same loaded VRMA indices as PoolPlayer.
@interface TrackChoice : StarButton
@property(nonatomic) BOOL current;
@end
@implementation TrackChoice
-(void)drawRect:(NSRect)dirty{
    NSRect r=NSInsetRect(self.bounds,1,1);
    BOOL hot=self.hovered || self.highlighted || self.window.firstResponder==self;
    pill(r,10,_current?ink(0xffe8b9):hot?ink(0xffefce):ivory());
    starLine(r,10,_current || hot?accent():rim());
    NSBezierPath *p=[NSBezierPath bezierPath];
    if(_current){
        [p moveToPoint:NSMakePoint(14,21)];[p lineToPoint:NSMakePoint(19,26)];[p lineToPoint:NSMakePoint(29,15)];
    }else{
        [p moveToPoint:NSMakePoint(16,14)];[p lineToPoint:NSMakePoint(27,21)];[p lineToPoint:NSMakePoint(16,28)];[p closePath];
    }
    [(_current?accent():plum()) setStroke];p.lineWidth=2;p.lineJoinStyle=NSLineJoinStyleRound;[p stroke];
    caption(self.title,NSMakeRect(41,11,NSWidth(r)-110,22),largeType?16:15,plum(),NSTextAlignmentLeft);
    caption(@"VRMA",NSMakeRect(NSWidth(r)-62,13,49,20),12,accent(),NSTextAlignmentRight);
}
@end
@interface DanceScrubber : NSView
-(void)seekAt:(CGFloat)x;
@end
@implementation DanceScrubber
-(NSView *)hitTest:(NSPoint)point{return NSPointInRect(point,self.frame)?self:nil;}
-(void)mouseDown:(NSEvent *)e {
    if(![menuStats[@"performing"] boolValue] || [menuStats[@"following"] boolValue])return;
    [self seekAt:[self convertPoint:e.locationInWindow fromView:nil].x];
}
-(void)seekAt:(CGFloat)x {
    x=MAX(0,MIN(NSWidth(self.bounds),x));
    queue([NSString stringWithFormat:@"dance:seek:%d",(int)round(1000*x/NSWidth(self.bounds))]);
}
-(void)mouseDragged:(NSEvent *)e{[self mouseDown:e];}
@end
@interface DanceSurface : MenuSurface <NSSearchFieldDelegate>
@property(nonatomic,strong) NSSearchField *search;
@property(nonatomic,strong) NSScrollView *list;
@property(nonatomic,strong) NSTextField *track,*elapsed,*duration,*speed;
@property(nonatomic,strong) NSView *meter;
@property(nonatomic,strong) NSButton *play,*cycle;
@property(nonatomic,copy) NSArray *titles;
@property(nonatomic) BOOL playing,paused;
@property(nonatomic) NSInteger active;
@end
@implementation DanceSurface
-(void)drawRect:(NSRect)dirty{
    starSurface(self.bounds,NO,76);starTitleIcon(5,NSMakePoint(30,667));
    starHeading(tr(@"Dance"),NSMakeRect(53,650,130,34),21);
    caption([@"✦   " stringByAppendingString:tr(@"Motion library")],NSMakeRect(46,576,320,27),17,accent(),NSTextAlignmentLeft);
}
-(NSTextField *)label:(NSRect)rect {
    NSTextField *f=[NSTextField labelWithString:@""];f.frame=rect;f.textColor=plum();f.font=roundFont(13,0);
    [self addSubview:f];return f;
}
-(void)action:(NSButton *)sender {
    if([sender.identifier isEqual:@"transport"])queue(_paused || _playing?@"dance:pause":@"dance:manual");
    else queue(sender.identifier);
}
-(NSButton *)icon:(NSString *)symbol title:(NSString *)title action:(NSString *)command x:(CGFloat)x y:(CGFloat)y size:(CGFloat)size {
    NSButton *b=[NSButton buttonWithTitle:@"" target:self action:@selector(action:)];
    b.image=[[NSImage imageWithSystemSymbolName:symbol accessibilityDescription:tr(title)] imageWithSymbolConfiguration:[NSImageSymbolConfiguration configurationWithPointSize:size weight:NSFontWeightMedium]];
    b.frame=NSMakeRect(x-size*.65,y-size*.65,size*1.3,size*1.3);
    b.bordered=NO;b.contentTintColor=ink(0x596484);b.identifier=command;
    b.accessibilityLabel=tr(title);b.toolTip=tr(title);[self addSubview:b];return b;
}
-(instancetype)initWithMenu:(id)owner {
    if(!(self=[super initWithFrame:NSMakeRect(0,0,482,705)]))return nil;
    _search=[[NSSearchField alloc] initWithFrame:NSMakeRect(58,648,318,22)];
    _search.placeholderString=tr(@"Search dances");_search.delegate=self;_search.font=roundFont(15,0);
    _search.bordered=NO;_search.placeholderAttributedString=[[NSAttributedString alloc] initWithString:tr(@"Search dances") attributes:@{NSForegroundColorAttributeName:plum()}];_search.focusRingType=NSFocusRingTypeNone;_search.wantsLayer=YES;
    _search.layer.backgroundColor=ivory().CGColor;_search.layer.cornerRadius=11;
    StarField *field=[[StarField alloc] initWithFrame:NSMakeRect(186,648,218,37)];
    field.wantsLayer=YES;field.layer.cornerRadius=11;field.layer.backgroundColor=ivory().CGColor;
    _search.frame=NSMakeRect(10,7,198,23);
    _search.drawsBackground=NO;_search.layer.backgroundColor=NSColor.clearColor.CGColor;
    [field addSubview:_search];[field bind:_search dark:NO];[self addSubview:field];
    NSButton *more=[self icon:@"ellipsis.circle.fill" title:@"Dance" action:@"more" x:437 y:667 size:30];
    more.contentTintColor=gold();more.target=owner;more.action=@selector(danceOptions:);
    _list=[[NSScrollView alloc] initWithFrame:NSMakeRect(45,245,397,324)];
    _list.drawsBackground=NO;_list.hasVerticalScroller=YES;_list.autohidesScrollers=YES;[self addSubview:_list];
    _track=[self label:NSMakeRect(47,188,388,29)];_track.alignment=NSTextAlignmentCenter;_track.font=roundFont(19,0);
    _track.lineBreakMode=NSLineBreakByTruncatingMiddle;
    _elapsed=[self label:NSMakeRect(51,120,85,20)];
    _duration=[self label:NSMakeRect(350,120,78,20)];_duration.alignment=NSTextAlignmentRight;
    _speed=[self label:NSMakeRect(340,157,90,22)];_speed.alignment=NSTextAlignmentRight;
    DanceScrubber *scrub=[[DanceScrubber alloc] initWithFrame:NSMakeRect(54,136,374,20)];
    [self addSubview:scrub];
    NSView *bar=[[NSView alloc] initWithFrame:NSMakeRect(0,8,374,5)];
    bar.wantsLayer=YES;bar.layer.backgroundColor=ink(0xcac4b7).CGColor;bar.layer.cornerRadius=2.5;
    [scrub addSubview:bar];_meter=[[NSView alloc] initWithFrame:bar.bounds];_meter.wantsLayer=YES;
    _meter.layer.backgroundColor=jade().CGColor;[bar addSubview:_meter];
    _cycle=[self icon:@"repeat" title:@"Cycle" action:@"dance:cycle" x:73 y:73 size:23];
    [self icon:@"backward.end.fill" title:@"Previous dance" action:@"dance:previous" x:128 y:73 size:25];
    _play=[self icon:@"play.circle.fill" title:@"Manual dance" action:@"transport" x:204 y:73 size:55];
    [self icon:@"stop.fill" title:@"Stop" action:@"dance:stop" x:278 y:73 size:24];
    [self icon:@"forward.end.fill" title:@"Next dance" action:@"dance:next" x:353 y:73 size:25];
    NSButton *add=[self icon:@"plus" title:@"Import dance…" action:@"vrma:Dance" x:409 y:73 size:23];
    add.target=owner;add.action=@selector(importDance:);
    return self;
}
-(void)controlTextDidChange:(NSNotification *)notification{[self filter];}
-(void)filter {
    NSMutableArray *matches=[NSMutableArray new];
    for(NSUInteger i=0;i<_titles.count;i++)if(!_search.stringValue.length || [_titles[i] localizedCaseInsensitiveContainsString:_search.stringValue])[matches addObject:@(i)];
    NSView *body=[[NSView alloc] initWithFrame:NSMakeRect(0,0,375,MAX(324,matches.count*48))];
    CGFloat y=NSHeight(body.bounds);
    for(NSNumber *index in matches){
        TrackChoice *b=[TrackChoice buttonWithTitle:_titles[index.integerValue] target:self action:@selector(action:)];
        b.enabled=![menuStats[@"following"] boolValue];b.tag=index.integerValue;b.identifier=[@"dance:clip:" stringByAppendingString:index.stringValue];b.bordered=NO;b.alignment=NSTextAlignmentLeft;
        y-=48;b.frame=NSMakeRect(6,y,365,42);b.toolTip=b.title;b.contentTintColor=plum();
        b.wantsLayer=YES;b.accessibilityLabel=b.title;
        [body addSubview:b];
    }
    if(!matches.count){
        NSTextField *empty=[NSTextField labelWithString:tr(_titles.count?@"Search dances":@"Import dance…")];
        empty.frame=NSMakeRect(0,140,375,32);empty.textColor=accent();empty.alignment=NSTextAlignmentCenter;
        [body addSubview:empty];
    }
    _active=-2;_list.documentView=body;[body scrollPoint:NSMakePoint(0,NSHeight(body.frame)-324)];
}
-(void)sync {
    NSArray *names=menuStats[@"danceClips"]?:@[];
    if(![_titles isEqual:names]){_titles=names;[self filter];}
    _playing=[menuStats[@"performing"] boolValue] || commandIn(menu,@"dance:manual").state==NSControlStateValueOn;
    BOOL linked=[menuStats[@"following"] boolValue];
    for(NSView *v in self.subviews)if([v isKindOfClass:NSButton.class] && [v.identifier hasPrefix:@"dance:"] && ![v.identifier isEqual:@"dance:stop"]){
        [(NSButton *)v setEnabled:!linked];
    }
    _play.enabled=!linked;
    for(NSView *view in _list.documentView.subviews)if([view isKindOfClass:TrackChoice.class])[(NSButton *)view setEnabled:!linked];
    _paused=commandIn(menu,@"dance:pause").state==NSControlStateValueOn;
    _cycle.contentTintColor=commandIn(menu,@"dance:cycle").state?plum():ink(0x596484);
    _play.image=[[NSImage imageWithSystemSymbolName:_playing && !_paused?@"pause.circle.fill":@"play.circle.fill" accessibilityDescription:nil] imageWithSymbolConfiguration:[NSImageSymbolConfiguration configurationWithPointSize:55 weight:NSFontWeightMedium]];
    _play.accessibilityLabel=_play.toolTip=tr(_playing && !_paused?@"Pause":@"Manual dance");
}
-(void)update:(float)elapsed duration:(float)duration rate:(float)rate index:(int)index {
    BOOL clip=index>=0 && index<_titles.count;
    NSInteger active=clip?index:-1;
    if(_active!=active){
        _active=active;
        for(TrackChoice *item in _list.documentView.subviews){
            if(![item isKindOfClass:TrackChoice.class])continue;
            BOOL selected=item.tag==active;
            if(item.current!=selected){
                starDissolve(item);item.current=selected;item.needsDisplay=YES;
                item.accessibilityValue=tr(selected?@"On":@"Off");
            }
        }
    }
    _track.stringValue=clip?_titles[index]:_playing?[NSString stringWithFormat:@"%@  #%02d",tr(@"Dance"),[menuStats[@"slot"] intValue]+1]:_titles.firstObject?:tr(@"Import dance…");
    if([menuStats[@"following"] boolValue])_track.stringValue=menuStats[@"remoteTitle"]?:tr(@"Controlled by main window");
    else if([menuStats[@"scheduled"] boolValue])_track.stringValue=tr(@"Preparing dance…");
    else if([menuStats[@"waitingApp"] boolValue] && !_playing)_track.stringValue=tr(@"Waiting for app");
    int pos=MAX(0,(int)elapsed),total=(_playing || clip)?MAX(0,(int)duration):0;
    _elapsed.attributedStringValue=panelString([NSString stringWithFormat:@"%02d:%02d",pos/60,pos%60],12,2,80,plum());
    _duration.attributedStringValue=panelString([NSString stringWithFormat:@"%02d:%02d",total/60,total%60],12,2,78,plum());
    _speed.stringValue=[NSString stringWithFormat:@"%.2f×",rate];
    _meter.frame=NSMakeRect(0,0,duration>0 && (_playing || clip)?374*MIN(1,elapsed/duration):0,5);
}
@end
