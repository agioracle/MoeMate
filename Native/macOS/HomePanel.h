// Getting started, theme preview and reversible window preferences.
@interface MMHomeArt : NSView
@property(nonatomic) NSInteger symbol,preset;
@property(nonatomic) CGFloat hue,saturation;
@end
static CGFloat presetShift(NSInteger index){return index==1?-.12:index==2?.46:0;}
@implementation MMHomeArt
-(void)drawRect:(NSRect)dirty{
    CGFloat before=toneHue,sat=toneSat;
    toneHue=_hue+presetShift(_preset);toneSat=_saturation;
    CGFloat mid=NSMidX(self.bounds),y=NSMidY(self.bounds);
    pill(self.bounds,19,ink(0x293853));
    for(int i=0;i<3;i++){
        CGFloat r=42+12*i;
        [[gold() colorWithAlphaComponent:.5-.15*i] setStroke];
        [[NSBezierPath bezierPathWithOvalInRect:NSMakeRect(mid-r,y-r,r*2,r*2)] stroke];
    }
    for(int i=0;i<4;i++)for(int sign=-1;sign<=1;sign+=2)
        starDiamond(NSMakePoint(mid+sign*(82+i*29),y+sign*(i%2?12:-12)),i==1?6:3,gold());
    dot(mid,y,37,ink(0x405a7b));
    [NSGraphicsContext saveGraphicsState];
    NSAffineTransform *t=[NSAffineTransform transform];[t translateXBy:mid-22 yBy:y+22];[t scaleXBy:44./24 yBy:-44./24];[t concat];
    starIcon(_symbol,ivory());[NSGraphicsContext restoreGraphicsState];
    toneHue=before;toneSat=sat;
}
@end
@interface MMHome : NSObject
@property(nonatomic,strong) PetalPanel *window;
@property(nonatomic,strong) NSView *body;
@property(nonatomic,strong) MMHomeArt *art;
@property(nonatomic,strong) CharmChoice *languages;
@property(nonatomic,strong) NSSegmentedControl *presets;
@property(nonatomic,strong) NSSlider *hue,*saturation;
@property(nonatomic,strong) NSTextField *hueText,*satText,*status;
@property(nonatomic,copy) NSString *language;
@property(nonatomic) NSInteger mode,step;
@property(nonatomic) BOOL didApply;
-(void)render;
-(void)sync;
@end
static MMHome *home;
@implementation MMHome
-(instancetype)init{
    if(!(self=[super init]))return nil;
    _window=[[PetalPanel alloc] initWithContentRect:NSMakeRect(0,0,482,480) styleMask:NSWindowStyleMaskTitled|NSWindowStyleMaskClosable backing:NSBackingStoreBuffered defer:NO];
    _window.level=NSFloatingWindowLevel;_window.releasedWhenClosed=NO;_window.hidesOnDeactivate=NO;
    _window.closeButton.target=self;_window.closeButton.action=@selector(finish:);
    return self;
}
-(NSButton *)button:(NSString *)name op:(NSString *)op x:(CGFloat)x width:(CGFloat)width{
    NSButton *b=[StarButton buttonWithTitle:tr(name) target:self action:@selector(press:)];
    b.frame=NSMakeRect(x,4,width,42);b.identifier=op;petalControl(b);fitControl(b,b.title);[_body addSubview:b];return b;
}
-(void)finish:(id)sender{
    if(_mode==18)queue(@"tourDone");
    if(sender==_window.closeButton)[_window close];else [_window goBack:nil];
}
-(void)press:(NSButton *)sender{
    NSString *op=sender.identifier;
    if([op isEqual:@"next"] || [op isEqual:@"previous"]){
        _step+=[op isEqual:@"next"]?1:-1;[self render];starDissolve(_body);return;
    }
    if([op isEqual:@"keys"]){queueChild(_window,@"guide");return;}
    if([op isEqual:@"defaults"]){
        _presets.selectedSegment=0;_hue.integerValue=0;_saturation.integerValue=100;[self preview:nil];return;
    }
    if([op isEqual:@"apply"]){
        queue([NSString stringWithFormat:@"palette:%ld,%ld,%ld",(long)_presets.selectedSegment,(long)_hue.integerValue,(long)_saturation.integerValue]);return;
    }
    if([op isEqual:@"confirmReset"] || [op isEqual:@"undoReset"]){queue(op);return;}
    [self finish:sender];
}
-(void)pick:(CharmChoice *)sender{
    eventSounds|=16;
    queue(sender.selectedItem.representedObject);
}
-(void)preview:(id)sender{
    _art.hue=_hue.doubleValue/360;_art.saturation=_saturation.doubleValue/100;
    _art.preset=_presets.selectedSegment;_art.needsDisplay=YES;
    _hueText.stringValue=[NSString stringWithFormat:@"%ld°",(long)_hue.integerValue];
    _satText.stringValue=[NSString stringWithFormat:@"%ld%%",(long)_saturation.integerValue];
    if(sender)eventSounds|=8;
}
-(void)sync{
    if(![_language isEqual:menuStats[@"language"]])[self render];
}
-(void)render{
    _language=menuStats[@"language"];
    [_body removeFromSuperview];_body=[[NSView alloc] initWithFrame:NSMakeRect(22,17,438,451)];
    [_window.contentView addSubview:_body];_window.contentView.needsDisplay=YES;
    _window.title=tr(_mode==18?@"Quick start":_mode==19?@"Theme":@"Reset settings");
    _status=clockLabel(_body,@"",NSMakeRect(4,47,430,22),13);_status.alignment=NSTextAlignmentCenter;
    _art=[[MMHomeArt alloc] initWithFrame:NSMakeRect(3,294,432,148)];
    _art.symbol=7;_art.preset=[menuStats[@"theme"] integerValue];
    _art.hue=[menuStats[@"uiHueShift"] doubleValue];_art.saturation=toneSat;
    [_body addSubview:_art];
    if(_mode==19){
        _presets=[CharmTabs segmentedControlWithLabels:@[tr(@"Indigo"),tr(@"Teal"),tr(@"Orange")] trackingMode:NSSegmentSwitchTrackingSelectOne target:self action:@selector(preview:)];
        _presets.frame=NSMakeRect(4,233,430,40);_presets.selectedSegment=_art.preset;[_body addSubview:_presets];
        for(int i=0;i<2;i++){
            CGFloat y=177-i*83;
            NSString *label=tr(i?@"Saturation":@"Hue");
            clockLabel(_body,label,NSMakeRect(8,y+7,315,26),16);
            NSTextField *value=clockLabel(_body,@"",NSMakeRect(327,y+7,99,26),16);value.alignment=NSTextAlignmentRight;
            CharmSlider *slider=[CharmSlider sliderWithValue:round(i?_art.saturation*100:_art.hue*360) minValue:0 maxValue:i?200:360 target:self action:@selector(preview:)];
            slider.frame=NSMakeRect(6,y-24,424,26);slider.continuous=YES;slider.accessibilityLabel=label;[_body addSubview:slider];
            if(i){_saturation=slider;_satText=value;}else{_hue=slider;_hueText=value;}
        }
        [self preview:nil];
        [self button:@"Reset" op:@"defaults" x:3 width:122];
        [self button:@"Cancel" op:@"cancel" x:137 width:130];
        [self button:@"Apply" op:@"apply" x:280 width:155];return;
    }
    BOOL tour=_mode==18;
    NSString *title=@"Reset settings",*copy=@"Reset scope";
    if(tour){
        _art.symbol=[@[@10,@7,@2,@11,@9][_step] intValue];
        title=@[@"Language",@"Switch character",@"Feed / Play",@"Hide at screen edge",@"Reminders"][_step];
        copy=@[@"Tour language",@"Tour library",@"Tour actions",@"Tour edge",@"Tour time"][_step];
        for(int i=0;i<5;i++){
            NSView *mark=[[NSView alloc] initWithFrame:NSMakeRect(160+i*25,271,18,5)];
            mark.wantsLayer=YES;mark.layer.cornerRadius=2.5;mark.layer.backgroundColor=(i==_step?accent():rim()).CGColor;[_body addSubview:mark];
        }
    }
    clockLabel(_body,tr(title),NSMakeRect(3,219,430,39),22).alignment=NSTextAlignmentCenter;
    NSTextField *detail=[NSTextField wrappingLabelWithString:tr(copy)];
    detail.frame=NSMakeRect(12,107,414,104);detail.alignment=NSTextAlignmentCenter;
    detail.textColor=plum();detail.font=panelFont(largeType?17:16);[_body addSubview:detail];
    if(!tour){
        [self button:@"Cancel" op:@"cancel" x:2 width:115];
        [self button:@"Undo" op:@"undoReset" x:125 width:116].enabled=[menuStats[@"canUndoSettings"] boolValue];
        [self button:@"Reset settings" op:@"confirmReset" x:250 width:186];
        if(_didApply)_status.stringValue=tr(@"Saved");
        return;
    }
    if(_step==0){
        _languages=[[CharmChoice alloc] initWithFrame:NSMakeRect(63,86,312,42) pullsDown:NO];
        for(NSMenuItem *entry in menuSource(menu,@"Language").submenu.itemArray){
            [_languages addItemWithTitle:entry.title];_languages.lastItem.representedObject=entry.representedObject;
            if(entry.state)[_languages selectItem:_languages.lastItem];
        }
        _languages.target=self;_languages.action=@selector(pick:);_languages.accessibilityLabel=tr(@"Language");[_body addSubview:_languages];
    }else{
        NSString *hint=@[@"",@"⌘ O   ·   F1 / M",@"F   ·   C   ·   B   ·   L",recallKey?@"⇧ ⌥ ⌘ M":tr(@"Menu"),@"R   ·   J"][_step];
        clockLabel(_body,hint,NSMakeRect(4,85,430,33),18).alignment=NSTextAlignmentCenter;
    }
    [self button:_step?@"Back":@"Skip" op:_step?@"previous":@"skip" x:3 width:116];
    [self button:@"Shortcuts" op:@"keys" x:129 width:135];
    [self button:_step==4?@"Finish":@"Next" op:_step==4?@"finish":@"next" x:274 width:161];
}
@end
static void homeCommand(int mode){
    if(mode==22){home.status.stringValue=tr(@"Save failed");return;}
    if(mode==21){
        if(home.mode==19)[home finish:nil];
        else{home.didApply=YES;[home render];}
        return;
    }
    if(!home)home=[MMHome new];
    home.mode=mode;home.step=0;home.didApply=NO;
    preparePanel(home.window,mode==18?@"tour":mode==19?@"appearance":@"resetSettings");
    if(home.window.returnAction){
        dispatch_block_t old=home.window.returnAction;
        home.window.returnAction=^{
            if(wheel)old();
            else{showWheel();[wheel openSection:7];}
        };
    }
    [home render];[NSApp activateIgnoringOtherApps:YES];[home.window makeKeyAndOrderFront:nil];
}
