@interface Tuning : NSObject
@property(nonatomic,strong) NSPanel *panel;
@property(nonatomic,strong) NSMutableArray *sliders,*values;
@property(nonatomic,strong) NSTextField *summary;
@end
@implementation Tuning
-(void)apply:(NSControl *)sender {
    if([sender isKindOfClass:NSSlider.class])
        queue([NSString stringWithFormat:@"adjust:%ld:%ld",(long)sender.tag,(long)sender.integerValue]);
    else queue(sender.identifier);
}
-(instancetype)init {
    if(!(self=[super init]))return nil;
    _panel=[[PetalPanel alloc] initWithContentRect:NSMakeRect(0,0,440,371)
        styleMask:NSWindowStyleMaskTitled|NSWindowStyleMaskClosable backing:NSBackingStoreBuffered defer:NO];
    ((PetalBackdrop *)_panel.contentView).symbol=7;
    _panel.title=[@"MoeMate · " stringByAppendingString:tr(@"Parameters")];
    _panel.releasedWhenClosed=NO;_panel.hidesOnDeactivate=NO;_panel.level=NSFloatingWindowLevel+1;
    _summary=[NSTextField labelWithString:@""];
    _summary.frame=NSMakeRect(20,315,400,38);_summary.maximumNumberOfLines=2;
    [_panel.contentView addSubview:_summary];
    _sliders=[NSMutableArray new];_values=[NSMutableArray new];
    NSMutableArray *above=[NSMutableArray new],*presets=[NSMutableArray new];
    int y=326,i=0;
    for(NSString *name in @[@"Head",@"Eyes",@"Spine",@"Size",@"Transition"]){
        NSTextField *l=[NSTextField labelWithString:name];
        l.frame=NSMakeRect(18,y,125,25);[_panel.contentView addSubview:l];
        NSSlider *s=[CharmSlider sliderWithValue:100 minValue:i==3?40:i==4?100:0 maxValue:i==3?115:i==4?3000:100 target:self action:@selector(apply:)];
        s.frame=NSMakeRect(145,y,196,25);s.continuous=NO;s.tag=i++;
        s.accessibilityLabel=tr(name);s.toolTip=tr(name);
        [_panel.contentView addSubview:s];[_sliders addObject:s];
        NSTextField *v=[NSTextField labelWithString:@""];
        v.frame=NSMakeRect(350,y,78,23);[_panel.contentView addSubview:v];[_values addObject:v];
        [above addObjectsFromArray:@[l,s,v]];y-=41;
    }
    for(int j=0;j<6;j++){
        NSButton *b=[StarButton buttonWithTitle:[NSString stringWithFormat:@"%@ %d",tr(j<3?@"Save":@"Use"),j%3+1] target:self action:@selector(apply:)];
        b.identifier=[NSString stringWithFormat:@"%@:%d",j<3?@"saveTune":@"useTune",j%3];
        [presets addObject:b];
        b.frame=NSMakeRect(13+138*(j%3),j<3?59:21,136,32);[_panel.contentView addSubview:b];
    }
    _summary.hidden=YES;
    decorate(_panel);
    StarDisclosure *more=[StarDisclosure buttonWithTitle:@"" target:nil action:NULL];
    more.frame=NSMakeRect(15,108,410,32);
    [more foldPanel:_panel title:@"Preset" height:88 details:presets above:above];
    return self;
}
@end
static Tuning *tuning;
static NSPanel *guide;
static void tutorial(void){
    if(!guide){
        guide=[[PetalPanel alloc] initWithContentRect:NSMakeRect(0,0,480,404) styleMask:NSWindowStyleMaskTitled|NSWindowStyleMaskClosable backing:NSBackingStoreBuffered defer:NO];
        guide.title=[@"MoeMate · " stringByAppendingString:tr(@"Quick start")];
        guide.releasedWhenClosed=NO;guide.level=NSFloatingWindowLevel+1;
        int y=350;
        for(NSArray *pair in @[@[@"⌘ O",@"Import VRM…"],@[@"F1 / M / Q",@"Menu"],@[@"K  /  P",@"Character / Motions"],@[@"I",@"Pet / hold hands"],@[@"F  /  C  /  B",@"Feed / Play"],@[@"G  /  T",@"Import / Use GLB"],@[@"V  /  Esc",@"Large view / Exit"],@[@"R  /  J",@"Reminders / PNG"],@[@"U",@"Parameters"]]){
            NSTextField *k=[NSTextField labelWithString:pair[0]];
            k.frame=NSMakeRect(24,y,125,24);k.textColor=accent();[guide.contentView addSubview:k];
            NSMutableArray *names=[NSMutableArray new];
            for(NSString *name in [pair[1] componentsSeparatedByString:@" / "])[names addObject:tr(name)];
            NSTextField *v=[NSTextField labelWithString:[names componentsJoinedByString:@"  /  "]];
            v.frame=NSMakeRect(153,y,309,24);[guide.contentView addSubview:v];y-=40;
        }
        decorate(guide);
    }
    preparePanel(guide,@"guide");[NSApp activateIgnoringOtherApps:YES];[guide makeKeyAndOrderFront:nil];
}
int MMTuning(const char *json,int open){
    __block int shown=0;
    mainCall(^{
        if(!open && !tuning.panel.visible)return;
        shown=1;
        if(!tuning)tuning=[Tuning new];
        NSDictionary *data=[NSJSONSerialization JSONObjectWithData:[NSData dataWithBytes:json length:strlen(json)] options:0 error:nil];
        tuning.summary.stringValue=data[@"details"];
        tuning.panel.contentView.toolTip=tuning.summary.stringValue;
        NSArray *saved=data[@"saved"];
        for(NSView *view in tuning.panel.contentView.subviews)
            if([view.identifier hasPrefix:@"useTune:"] && saved.count==3)
                [(NSButton *)view setEnabled:[saved[[view.identifier substringFromIndex:8].integerValue] boolValue]];
        int i=0;
        for(NSNumber *x in data[@"values"]){
            [tuning.sliders[i] setIntegerValue:x.integerValue];
            [tuning.values[i] setStringValue:[NSString stringWithFormat:@"%@%@",x,i==4?@" ms":@"%"]];
            i++;
        }
        if(open){preparePanel(tuning.panel,@"tuning");[NSApp activateIgnoringOtherApps:YES];[tuning.panel makeKeyAndOrderFront:nil];}
    });
    return shown;
}
