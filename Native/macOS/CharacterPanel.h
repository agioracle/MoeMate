@interface CharacterPanel : NSObject
@property(nonatomic,strong) NSPanel *panel;
@property(nonatomic,strong) NSTextField *title,*summary;
@property(nonatomic,strong) AvatarMedallion *portrait;
@property(nonatomic,strong) CharmToggle *chibi;
@property(nonatomic,strong) NSPopUpButton *personality;
@property(nonatomic,strong) NSMutableDictionary *switches;
@end
@implementation CharacterPanel
-(void)change:(NSControl *)sender {
    if(sender==_chibi){
        _chibi.enabled=NO;queue(_chibi.state?@"wear:chibi":@"wear:normal");
    }else if(sender==self.personality)queue([@"personality:" stringByAppendingString:@[@"Balanced",@"Playful",@"Quiet",@"Shy"][self.personality.indexOfSelectedItem]]);
    else if([@[@"studio",@"editor",@"tuning"] containsObject:sender.identifier])queueChild(_panel,sender.identifier);
    else queue(sender.identifier);
}
-(NSTextField *)label:(NSString *)text y:(int)y {
    NSTextField *label=[NSTextField labelWithString:text];
    label.frame=NSMakeRect(22,y,y<320?165:346,23);
    [self.panel.contentView addSubview:label];return label;
}
-(NSPopUpButton *)choices:(NSArray *)items y:(int)y {
    NSPopUpButton *p=[[CharmChoice alloc] initWithFrame:NSMakeRect(195,y,173,29) pullsDown:NO];
    [p addItemsWithTitles:items];p.target=self;p.action=@selector(change:);
    [self.panel.contentView addSubview:p];return p;
}
-(instancetype)init {
    if(!(self=[super init]))return nil;
    _panel=[[PetalPanel alloc] initWithContentRect:NSMakeRect(0,0,390,430)
        styleMask:NSWindowStyleMaskTitled|NSWindowStyleMaskClosable backing:NSBackingStoreBuffered defer:NO];
    ((PetalBackdrop *)_panel.contentView).symbol=10;
    _panel.title=[@"MoeMate · " stringByAppendingString:tr(@"Character settings")];_panel.releasedWhenClosed=NO;
    _panel.hidesOnDeactivate=NO;_panel.level=NSFloatingWindowLevel;
    _portrait=[[AvatarMedallion alloc] initWithFrame:NSMakeRect(19,341,74,74)];
    _portrait.wantsLayer=YES;[_panel.contentView addSubview:_portrait];
    _title=[self label:@"" y:382];_title.font=[NSFont boldSystemFontOfSize:17];
    _summary=[self label:@"" y:353];_summary.textColor=accent();
    for(NSTextField *line in @[_title,_summary])line.frame=NSMakeRect(104,NSMinY(line.frame),265,23);
    NSView *card=[[NSView alloc] initWithFrame:NSMakeRect(14,63,362,260)];
    card.wantsLayer=YES;card.layer.cornerRadius=14;card.layer.backgroundColor=ivory().CGColor;
    [_panel.contentView addSubview:card];
    _chibi=[CharmToggle checkboxWithTitle:@"Chibi" target:self action:@selector(change:)];
    _chibi.identifier=@"chibi";_chibi.trailing=YES;_chibi.frame=NSMakeRect(24,272,342,40);
    [_panel.contentView addSubview:_chibi];
    [self label:@"Personality" y:226];
    _personality=[self choices:@[@"Balanced",@"Playful",@"Quiet",@"Shy"] y:224];
    _switches=[NSMutableDictionary new];
    int y=171;
    for(NSArray *pair in @[@[@"autonomous",@"Look around, stretch and yawn"],@[@"autoFace",@"Automatic expressions"],
        @[@"night",@"Night rest   23:00 – 07:00"]]) {
        CharmToggle *b=[CharmToggle checkboxWithTitle:pair[1] target:self action:@selector(change:)];
        b.trailing=YES;b.frame=NSMakeRect(24,y,342,40);b.identifier=pair[0];_switches[pair[0]]=b;
        [_panel.contentView addSubview:b];y-=46;
    }
    int x=16;
    for(NSArray *pair in @[@[@"studio",@"Motions"],@[@"editor",@"Expressions"],@[@"tuning",@"Parameters"]]){
        NSButton *b=[StarButton buttonWithTitle:pair[1] target:self action:@selector(change:)];
        b.identifier=pair[0];b.frame=NSMakeRect(x,18,114,30);
        [_panel.contentView addSubview:b];x+=120;
    }
    decorate(_panel);
    return self;
}
@end
static CharacterPanel *character;
void MMCharacter(const char *json,int refresh) {
    mainCall(^{
        if(!json){[character.panel close];character=nil;return;}
        if(refresh && !character.panel.visible)return;
        if(!character)character=[CharacterPanel new];
        NSDictionary *data=[NSJSONSerialization JSONObjectWithData:[NSData dataWithBytes:json length:strlen(json)] options:0 error:nil];
        NSString *key=data[@"avatarId"]==NSNull.null || !data[@"avatarId"]?@"demo":[@"select:" stringByAppendingString:data[@"avatarId"]];
        if(![key isEqual:character.portrait.identifier] || !character.portrait.art)
            [character.portrait load:key path:[key isEqual:@"demo"]?nil:data[@"avatarFile"]];
        character.chibi.enabled=[data[@"canResize"] boolValue];
        character.chibi.state=[data[@"chibi"] boolValue]?1:0;
        character.title.stringValue=data[@"name"]?:@"MoeMate";
        character.summary.stringValue=data[@"summary"];
        fitControl(character.summary,character.summary.stringValue);
        character.title.toolTip=character.title.stringValue;
        [character.personality selectItemWithTitle:tr(data[@"personality"])];
        for(NSString *key in character.switches){
            NSButton *b=character.switches[key];b.state=[data[key] boolValue]?1:0;
        }
        if(!refresh){preparePanel(character.panel,@"character");[NSApp activateIgnoringOtherApps:YES];[character.panel makeKeyAndOrderFront:nil];}
    });
}
