// The edit session belongs to the avatar revision that opened it.
static NSArray *roleKeys(void){
    return @[@"random",@"idle",@"drag",@"release",@"seat",@"walk",@"sleep",@"wake",@"dance",@"head",@"hand",@"shoulder",@"food",@"toy",@"chat",@"minecraft",@"hello",@"left",@"right"];
}
static NSArray *roleLabels(void){
    return @[@"Random message",@"Idle",@"Drag",@"Drop item",@"Seat",@"Walk",@"Sleep",@"Wake",@"Dance",@"Pet head",@"Hold hands",@"Shoulder",@"Food",@"Toys",@"Chat",@"Minecraft",@"Greeting",@"Left hand",@"Right hand"];
}
static NSString *roleTitle(NSString *key){
    NSUInteger index=[roleKeys() indexOfObject:key];return index==NSNotFound?key:tr(roleLabels()[index]);
}
@interface RoleMessages : NSObject
@property(nonatomic,strong) PetalPanel *window;
@property(nonatomic,strong) NSView *page;
@property(nonatomic,strong) NSTextField *entry,*error;
@property(nonatomic,strong) NSMutableDictionary *controls;
@property(nonatomic,strong) NSDictionary *draft;
@property(nonatomic,copy) dispatch_block_t restore;
@property(nonatomic,strong) NSNumber *session;
@property(nonatomic) BOOL editing;
-(void)list;
-(void)edit:(NSDictionary *)item;
@end
static RoleMessages *roleMessages;
@implementation RoleMessages
-(instancetype)init {
    if(!(self=[super init]))return nil;
    _window=[[PetalPanel alloc] initWithContentRect:NSMakeRect(0,0,482,635) styleMask:NSWindowStyleMaskTitled|NSWindowStyleMaskClosable backing:NSBackingStoreBuffered defer:NO];
    _window.title=tr(@"Character messages");_window.releasedWhenClosed=NO;_window.hidesOnDeactivate=NO;
    _window.level=NSFloatingWindowLevel;((PetalBackdrop *)_window.contentView).symbol=1;
    return self;
}
-(NSButton *)button:(NSString *)key name:(NSString *)name parent:(NSView *)view frame:(NSRect)frame {
    NSButton *b=[StarButton buttonWithTitle:tr(name) target:self action:@selector(send:)];
    b.identifier=key;b.frame=frame;petalControl(b);fitControl(b,b.title);[view addSubview:b];return b;
}
-(void)clear {
    [_page removeFromSuperview];_page=[[NSView alloc] initWithFrame:NSMakeRect(22,17,438,554)];
    [_window.contentView addSubview:_page];
}
-(void)list {
    _editing=NO;_draft=nil;_session=menuStats[@"eventRevision"];_window.returnAction=_restore;
    [self clear];
    NSArray *rows=menuStats[@"messages"]?:@[];
    NSString *name=menuStats[@"currentName"]?:@"Orbit";
    clockLabel(_page,[NSString stringWithFormat:@"%@   ·   %lu / 128",name,(unsigned long)rows.count],NSMakeRect(5,507,241,37),17).textColor=accent();
    [self button:@"add" name:@"Add message" parent:_page frame:NSMakeRect(248,505,188,42)].enabled=rows.count<128;
    NSButton *random=[NSButton checkboxWithTitle:tr(@"Occasional messages") target:self action:@selector(send:)];
    random.state=[menuStats[@"bubbles"] boolValue];random.identifier=@"bubbles";
    random.frame=NSMakeRect(6,458,423,33);petalControl(random);[_page addSubview:random];
    NSScrollView *scroll=[[NSScrollView alloc] initWithFrame:NSMakeRect(0,69,438,381)];
    scroll.hasVerticalScroller=YES;scroll.autohidesScrollers=YES;scroll.scrollerStyle=NSScrollerStyleOverlay;scroll.drawsBackground=NO;
    NSView *body=[[NSView alloc] initWithFrame:NSMakeRect(0,0,430,MAX(381,rows.count*86))];
    CGFloat y=NSHeight(body.frame);
    if(!rows.count)clockLabel(body,tr(@"No custom messages"),NSMakeRect(8,198,411,33),17).alignment=NSTextAlignmentCenter;
    for(NSDictionary *item in rows){
        y-=86;NSView *card=clockCard(body,NSMakeRect(2,y+5,424,77));
        NSString *summary=[NSString stringWithFormat:@"%@  ·  %@%%  ·  %@ s",roleTitle(item[@"trigger"]),item[@"chance"],item[@"cooldown"]];
        clockLabel(card,summary,NSMakeRect(15,11,216,23),13).textColor=accent();
        clockLabel(card,[item[@"text"] length]?item[@"text"]:roleTitle(item[@"trigger"]),NSMakeRect(15,37,215,26),16);
        [self button:[@"toggle:" stringByAppendingString:item[@"id"]] name:[item[@"enabled"] boolValue]?@"Disable":@"Enable" parent:card frame:NSMakeRect(236,20,86,36)];
        [self button:[@"edit:" stringByAppendingString:item[@"id"]] name:@"Edit" parent:card frame:NSMakeRect(328,20,85,36)];
    }
    scroll.documentView=body;[_page addSubview:scroll];[body scrollPoint:NSMakePoint(0,NSHeight(body.frame)-381)];
    clockLabel(_page,[NSString stringWithFormat:@"%@  ·  %@",tr(@"Voice & effects"),menuStats[@"voiceCount"]?:@0],NSMakeRect(4,10,203,35),15);
    [self button:@"voices" name:@"Choose voice folder…" parent:_page frame:NSMakeRect(210,6,225,42)];
}
-(void)choice:(NSString *)key name:(NSString *)name keys:(NSArray *)keys labels:(NSArray *)labels x:(CGFloat)x y:(CGFloat)y {
    clockLabel(_page,tr(name),NSMakeRect(x,y+41,205,22),14).textColor=accent();
    CharmChoice *control=[[CharmChoice alloc] initWithFrame:NSMakeRect(x,y,207,38) pullsDown:NO];
    for(NSUInteger i=0;i<keys.count;i++){
        [control addItemWithTitle:labels?tr(labels[i]):[keys[i] description]];
        control.lastItem.representedObject=keys[i];
        if([keys[i] isEqual:_draft[key]])[control selectItem:control.lastItem];
    }
    control.target=self;control.action=@selector(chosen:);control.accessibilityLabel=tr(name);
    [_page addSubview:control];_controls[key]=control;
}
-(void)chosen:(id)sender{eventSounds|=16;}
-(void)edit:(NSDictionary *)item {
    _draft=item?:@{@"trigger":@"random",@"chance":@60,@"weight":@1,@"cooldown":@10,@"enabled":@YES};
    _editing=YES;_controls=[NSMutableDictionary new];[self clear];
    __weak RoleMessages *weak=self;
    _window.returnAction=^{[weak list];[weak.window makeKeyAndOrderFront:nil];};
    clockLabel(_page,tr(@"Character messages"),NSMakeRect(4,524,412,25),15);
    StarField *field=[[StarField alloc] initWithFrame:NSMakeRect(4,477,429,42)];
    _entry=[NSTextField textFieldWithString:_draft[@"text"]?:@""];
    _entry.frame=NSMakeRect(10,9,408,24);_entry.usesSingleLineMode=YES;_entry.bezeled=NO;_entry.drawsBackground=NO;
    _entry.textColor=plum();_entry.font=panelFont(16);_entry.placeholderString=tr(@"Character messages");
    [field addSubview:_entry];[field bind:_entry dark:NO];[_page addSubview:field];
    NSArray *states=@[@"Idle",@"Drag",@"Seat",@"Walk",@"Sleep",@"Dance"],*personality=@[@"Balanced",@"Playful",@"Quiet",@"Shy"];
    [self choice:@"trigger" name:@"Trigger" keys:roleKeys() labels:roleLabels() x:4 y:398];
    [self choice:@"state" name:@"Required state" keys:[@[@""] arrayByAddingObjectsFromArray:states] labels:[@[@"Any"] arrayByAddingObjectsFromArray:states] x:227 y:398];
    [self choice:@"personality" name:@"Personality" keys:[@[@""] arrayByAddingObjectsFromArray:personality] labels:[@[@"Any"] arrayByAddingObjectsFromArray:personality] x:4 y:322];
    [self choice:@"style" name:@"Stance" keys:@[@"",@"standard",@"masculine"] labels:@[@"Any",@"Standard",@"Masculine stance"] x:227 y:322];
    NSMutableArray *percent=[NSMutableArray new],*weight=[NSMutableArray new];
    for(int i=0;i<=100;i++){[percent addObject:@(i)];if(i)[weight addObject:@(i)];}
    [self choice:@"chance" name:@"Chance %" keys:percent labels:nil x:4 y:246];
    [self choice:@"weight" name:@"Weight" keys:weight labels:nil x:227 y:246];
    [self choice:@"cooldown" name:@"Cooldown (s)" keys:@[@0,@1,@3,@5,@10,@15,@30,@60,@120,@300,@600,@1800,@3600] labels:nil x:4 y:170];
    [self choice:@"response" name:@"Reaction" keys:@[@"",@"smile",@"pose"] labels:@[@"Off",@"Smile",@"Next pose"] x:227 y:170];
    [self choice:@"prop" name:@"Show prop" keys:@[@0,@1,@2,@3,@4] labels:@[@"Off",@"Berry smoothie",@"Strawberry cake",@"Bouncy ball",@"Custom prop"] x:4 y:94];
    [self button:@"preview" name:@"Preview message" parent:_page frame:NSMakeRect(227,94,207,38)];
    _error=clockLabel(_page,@"",NSMakeRect(4,56,424,27),14);
    if(item)[self button:@"remove" name:@"Remove" parent:_page frame:NSMakeRect(4,5,120,42)];
    [self button:@"cancel" name:@"Cancel" parent:_page frame:NSMakeRect(138,5,128,42)];
    [self button:@"save" name:@"Save" parent:_page frame:NSMakeRect(279,5,155,42)];
}
-(void)send:(NSButton *)b {
    if(![_session isEqual:menuStats[@"eventRevision"]]){[_window close];return;}
    NSArray *parts=[b.identifier componentsSeparatedByString:@":"];
    NSString *op=parts.firstObject;eventSounds|=64;
    if([op isEqual:@"bubbles"]){eventSounds|=4;queue(@"bubbles");return;}
    if([op isEqual:@"add"]){[self edit:nil];return;}
    if([op isEqual:@"cancel"]){[self list];return;}
    if([op isEqual:@"voices"]){[drop choose:commandIn(menu,@"pickVoice")];return;}
    NSDictionary *rule=nil;
    if(parts.count>1){
        for(NSDictionary *item in menuStats[@"messages"])if([item[@"id"] isEqual:parts.lastObject])rule=item;
        if(!rule)return;
        if([op isEqual:@"edit"]){[self edit:rule];return;}
        eventSounds|=4;
    }else{
        NSMutableDictionary *edit=[_draft mutableCopy];
        for(NSString *key in _controls)edit[key]=[(CharmChoice *)_controls[key] selectedItem].representedObject;
        edit[@"text"]=[_entry.stringValue stringByTrimmingCharactersInSet:NSCharacterSet.whitespaceAndNewlineCharacterSet];
        if([op isEqual:@"remove"])rule=_draft;
        else if([edit[@"text"] length]>120 || (![edit[@"text"] length] && ![edit[@"response"] length] && ![edit[@"prop"] integerValue])){
            _error.stringValue=tr(@"Enter 1–120 characters");return;
        }else rule=edit;
    }
    NSData *json=[NSJSONSerialization dataWithJSONObject:@{@"rule":rule,@"action":op,@"revision":_session} options:0 error:nil];
    if(![op isEqual:@"preview"])_editing=NO;
    queue([@"editMessage:" stringByAppendingString:[[NSString alloc] initWithData:json encoding:NSUTF8StringEncoding]]);
}
@end
