// Preferences have their own view hierarchy, lifecycle and validation messages.
@interface DialogueSettings : NSObject <NSWindowDelegate>
@property(nonatomic,strong) NSPanel *panel;
@property(nonatomic,strong) NSTextField *status,*volumeText;
@property(nonatomic) BOOL resumeChat;
@property(nonatomic,strong) NSMutableDictionary *fields;
@property(nonatomic,strong) NSArray *pages;
@property(nonatomic,strong) NSMutableDictionary<NSString *,NSTextField *> *labels;
@property(nonatomic,strong) NSMutableArray<NSView *> *cards;
@property(nonatomic,strong) NSButton *more;
@property(nonatomic,strong) NSArray<NSButton *> *presets;
@property(nonatomic,strong) NSPopUpButton *systemLanguage;
@property(nonatomic) BOOL connectionDetails,speechDetails;
@property(nonatomic,strong) NSSegmentedControl *tabs;
@property(nonatomic,strong) NSDictionary *original;
@property(nonatomic) BOOL personaConflict;
@property(nonatomic,copy) NSString *loadedPersona;
@property(nonatomic,strong) NSButton *useLocalPersona,*useAgentPersona;
@end
@implementation DialogueSettings
-(NSString *)presetURL:(NSInteger)index {
    return index==1?@"https://api.anthropic.com/v1/messages":@"http://127.0.0.1:11434/v1/chat/completions";
}
-(BOOL)usesPreset:(NSInteger)index {
    return [[_fields[@"url"] stringValue] isEqual:[self presetURL:index]] && [_fields[@"protocol"] indexOfSelectedItem]==index;
}
-(void)tab:(id)sender {
    NSInteger chosen=_tabs.selectedSegment;
    if(chosen<0 || chosen>=_pages.count)return;
    for(int i=0;i<_pages.count;i++){
        NSView *page=_pages[i];
        if(i!=chosen && !page.hidden && [_panel.firstResponder isKindOfClass:NSTextView.class])
            [_panel makeFirstResponder:_tabs];
        page.hidden=i!=chosen;
    }
    [self layoutFields];
    if(sender)starArrive(_pages[chosen]);

}
-(void)toggleDetails:(id)sender {
    if(_tabs.selectedSegment==0)_connectionDetails=!_connectionDetails;
    else _speechDetails=!_speechDetails;
    [self changed:sender];
}
-(void)changed:(id)sender {
    [_panel makeFirstResponder:_tabs];
    [self layoutFields];
    starArrive(_pages[_tabs.selectedSegment]);
}
-(void)languageChanged:(NSPopUpButton *)sender {
    [_fields[@"language"] setStringValue:sender.selectedItem.representedObject];
}
-(void)volumeChanged:(NSSlider *)slider {
    _volumeText.stringValue=[NSString stringWithFormat:@"%ld%%",lround(slider.doubleValue*100)];
    slider.accessibilityValueDescription=_volumeText.stringValue;
}
-(void)layoutFields {
    NSInteger tab=_tabs.selectedSegment;
    NSView *page=_pages[tab];
    NSMutableArray *keys=[NSMutableArray new];
    NSInteger voice=[(NSPopUpButton *)_fields[@"voice"] indexOfSelectedItem];
    BOOL details=tab==0?_connectionDetails:_speechDetails;
    BOOL canExpand=tab==0 || (tab==1 && voice==2);
    if(tab==0){
        BOOL local=[self usesPreset:0],cloud=[self usesPreset:1];
        _labels[@"key"].stringValue=tr([_fields[@"agentEnabled"] state]==NSControlStateValueOn?@"API key (saved locally)":@"API key (session)");
        for(NSButton *b in _presets){
            BOOL active=b.tag?cloud:local;
            b.layer.backgroundColor=(active?ink(0xffe8b9):ivory()).CGColor;
            b.layer.borderColor=(active?accent():rim()).CGColor;
            b.accessibilityValue=@(active);
        }
        [keys addObject:@"agentEnabled"];
        [keys addObject:@"protocol"];
        [keys addObject:@"model"];
        if(details || !local)[keys addObject:@"url"];
        if(details || !local || [[_fields[@"key"] stringValue] length] || [[_fields[@"key"] placeholderString] length])
            [keys addObject:@"key"];
        [keys addObject:@"persona"];
        if(_personaConflict)[keys addObject:@"agentPersona"];
        if(details)[keys addObjectsFromArray:@[@"history",@"context",@"output",@"forget"]];
    }else if(tab==1){
        [keys addObject:@"voice"];
        if(voice)[keys addObjectsFromArray:@[@"language",@"autoSpeak",@"volume"]];
        if(voice==2){
            [keys addObjectsFromArray:@[@"voiceUrl",@"reference",@"authorized",@"prompt",@"promptLanguage"]];
            if(details || [[_fields[@"speechKey"] stringValue] length] || [[_fields[@"speechKey"] placeholderString] length])[keys addObject:@"speechKey"];
            if(details)[keys addObjectsFromArray:@[@"topK",@"topP",@"temperature",@"forgetSpeech"]];
        }
    }else{
        [keys addObjectsFromArray:@[@"minecraft",@"discord"]];
        if([_fields[@"discord"] state]==NSControlStateValueOn)[keys addObject:@"client"];
    }
    CGFloat height=keys.count*40+18+(tab==0?44:0)+(tab==0 && _personaConflict?40:0);
    _useLocalPersona.hidden=_useAgentPersona.hidden=tab!=0 || !_personaConflict;
    _useLocalPersona.frame=NSMakeRect(199,14,168,31);_useAgentPersona.frame=NSMakeRect(376,14,173,31);
    page.frame=NSMakeRect(18,61,564,height);
    _cards[tab].frame=page.bounds;
    CGFloat y=height-44;
    if(tab==0){
        for(NSButton *b in _presets)[b setFrameOrigin:NSMakePoint(15+b.tag*273,y)];
        y-=44;
    }
    for(NSString *key in _fields){
        NSTextField *label=_labels[key];
        if(label.superview!=page)continue;
        NSControl *c=_fields[key];
        NSView *host=[c isKindOfClass:NSTextField.class]?c.superview:c;
        NSUInteger index=[keys indexOfObject:key];
        label.hidden=host.hidden=index==NSNotFound;
        if(label.hidden)continue;
        CGFloat rowY=y-index*40;
        [label setFrameOrigin:NSMakePoint(15,rowY+3)];
        [host setFrameOrigin:NSMakePoint(NSMinX(host.frame),rowY)];
        if([key isEqual:@"volume"]){
            [_volumeText setFrameOrigin:NSMakePoint(492,rowY+3)];
            [self volumeChanged:(NSSlider *)c];
        }
        if([key isEqual:@"language"])label.stringValue=tr(voice==1?@"Language":@"Language (ja, zh, en…)");
        if([key isEqual:@"language"] && voice==1){
            host.hidden=YES;_systemLanguage.frame=host.frame;
            NSString *code=c.stringValue;
            NSInteger selected=[_systemLanguage indexOfItemWithRepresentedObject:code];
            if(selected<0){
                [_systemLanguage addItemWithTitle:code.length?code:@"—"];
                _systemLanguage.lastItem.representedObject=code;
                selected=_systemLanguage.numberOfItems-1;
            }
            [_systemLanguage selectItemAtIndex:selected];
        }
    }
    _volumeText.hidden=!voice;
    _systemLanguage.hidden=voice!=1;
    _more.hidden=!canExpand;
    disclosureTitle(_more,@"Advanced",details);
    [_tabs setFrameOrigin:NSMakePoint(22,height+74)];
    [(PetalPanel *)_panel fitHeight:height+174];
    [_panel recalculateKeyViewLoop];
}
-(void)addressEdited:(id)sender {
    // Never leave a typed key attached to a different service.
    [_fields[@"key"] setStringValue:@""];
    [_fields[@"key"] setPlaceholderString:@""];
    for(NSButton *b in _presets){
        b.layer.backgroundColor=ivory().CGColor;b.layer.borderColor=rim().CGColor;b.accessibilityValue=@NO;
    }
}
-(void)referenceEdited:(NSNotification *)event {
    [_fields[@"authorized"] setState:NSControlStateValueOff];
}
-(void)preset:(NSButton *)button {
    if([self usesPreset:button.tag])return;
    BOOL cloud=button.tag==1;
    [_fields[@"protocol"] selectItemAtIndex:cloud?1:0];
    [_fields[@"url"] setStringValue:[self presetURL:button.tag]];
    [_fields[@"model"] setStringValue:cloud?@"claude-sonnet-4-6":@"qwen2.5"];
    [_fields[@"key"] setStringValue:@""];
    [_fields[@"key"] setPlaceholderString:@""];
    [_fields[@"forget"] setState:NSControlStateValueOff];
    [self changed:button];
}
-(void)windowWillClose:(NSNotification *)note {
    [_fields[@"key"] setStringValue:@""];
    [_fields[@"forget"] setState:NSControlStateValueOff];
    _connectionDetails=_speechDetails=NO;_original=nil;
    if(_resumeChat){
        [chatPanel.panel makeKeyAndOrderFront:nil];
        [chatPanel.panel makeFirstResponder:chatPanel.input];
        chatPanel.input.currentEditor.selectedRange=NSMakeRange(chatPanel.input.stringValue.length,0);
    }
    _resumeChat=NO;
}
-(void)speechAddressEdited:(NSNotification *)notice {
    [_fields[@"speechKey"] setStringValue:@""];[_fields[@"speechKey"] setPlaceholderString:@""];
}
-(void)apply:(NSControl *)sender {
    NSString *action=sender.identifier;
    NSMutableDictionary *payload=[@{@"action":action} mutableCopy];
    if([action isEqual:@"personaLocal"])payload[@"persona"]=[_fields[@"persona"] stringValue];
    if([action isEqual:@"save"]){
        NSMutableDictionary *options=[NSMutableDictionary new];
        for(NSString *key in _fields){
            NSControl *c=_fields[key];
            id value=c.stringValue;
            if([c isKindOfClass:NSPopUpButton.class])value=@([(NSPopUpButton *)c indexOfSelectedItem]);
            else if([c isKindOfClass:NSButton.class])value=@([(NSButton *)c state]==NSControlStateValueOn);
            else if([c isKindOfClass:NSSlider.class])value=@(c.doubleValue);
            if(_original[key])options[key]=value;else payload[key]=value;
        }
        payload[@"options"]=options;
        [_fields[@"key"] setStringValue:@""];
        [_fields[@"speechKey"] setStringValue:@""];
        [_fields[@"forgetSpeech"] setState:NSControlStateValueOff];
        [_fields[@"forget"] setState:NSControlStateValueOff];
    }
    NSData *data=[NSJSONSerialization dataWithJSONObject:payload options:0 error:NULL];
    if(data)queue([@"dialog:" stringByAppendingString:[[NSString alloc] initWithData:data encoding:NSUTF8StringEncoding]]);
}
-(void)button:(NSString *)title action:(NSString *)action view:(NSView *)view x:(int)x y:(int)y {
    NSButton *b=[StarButton buttonWithTitle:tr(title) target:self action:@selector(apply:)];
    b.frame=NSMakeRect(x,y,106,32);b.identifier=action;fitControl(b,b.title);[view addSubview:b];
}
-(instancetype)init {
    if(!(self=[super init]))return nil;
    _fields=[NSMutableDictionary new];_labels=[NSMutableDictionary new];_cards=[NSMutableArray new];
    _panel=[[PetalPanel alloc] initWithContentRect:NSMakeRect(0,0,600,640)
        styleMask:NSWindowStyleMaskTitled|NSWindowStyleMaskClosable backing:NSBackingStoreBuffered defer:NO];
    ((PetalBackdrop *)_panel.contentView).symbol=1;
    _panel.releasedWhenClosed=NO;_panel.delegate=self;_panel.hidesOnDeactivate=NO;_panel.level=NSFloatingWindowLevel+1;
    _tabs=[CharmTabs segmentedControlWithLabels:@[tr(@"Connection"),tr(@"Speech"),tr(@"Events")]
        trackingMode:NSSegmentSwitchTrackingSelectOne target:self action:@selector(tab:)];
    _tabs.frame=NSMakeRect(22,587,556,36);_tabs.selectedSegment=0;[_panel.contentView addSubview:_tabs];
    _status=[NSTextField wrappingLabelWithString:@""];_status.frame=NSMakeRect(194,10,268,43);
    _status.maximumNumberOfLines=2;[_panel.contentView addSubview:_status];
    _more=[StarButton buttonWithTitle:@"" target:self action:@selector(toggleDetails:)];
    _more.frame=NSMakeRect(20,15,164,34);[_panel.contentView addSubview:_more];petalControl(_more);
    [self button:@"Save" action:@"save" view:_panel.contentView x:474 y:16];
    petalControl(_panel.contentView.subviews.lastObject);
    NSMutableArray *pages=[NSMutableArray new];_pages=pages;
    for(int i=0;i<3;i++){
        NSView *v=[[NSView alloc] initWithFrame:NSMakeRect(18,32,564,546)];
        v.wantsLayer=YES;[pages addObject:v];[_panel.contentView addSubview:v];

    }
    NSArray *sections=@[
        @[@"agentEnabled|Local Agent|?",@"protocol|API|OpenAI compatible|Anthropic|Letta local",@"url|Endpoint",@"model|Model",@"persona|Persona",@"agentPersona|Agent persona",
          @"history|History (0–100)",@"context|Context (256–131072)",@"output|Max tokens",@"key|API key (session)",@"forget|Forget key|?"],
        @[@"voice|Voice|Off|macOS|GPT-SoVITS",@"autoSpeak|Read replies|?",@"volume|Volume",@"language|Language (ja, zh, en…)",
          @"voiceUrl|GPT-SoVITS URL",@"reference|Reference path",@"authorized|Authorized voice|?",@"prompt|Reference text",
          @"promptLanguage|Reference language",@"topK|Top K (1–100)",@"topP|Top P (0–1)",@"temperature|Temperature (0–2)",@"speechKey|Speech key (session)",@"forgetSpeech|Forget speech key|?"],
        @[@"minecraft|Minecraft UDP 32145|?",@"client|Discord application ID",@"discord|Discord presence|?"]];
    int index=-1;
    for(NSArray *rows in sections){
        NSView *v=pages[++index];int y=497;
        CGFloat height=rows.count*40+16;
        NSView *card=[[NSView alloc] initWithFrame:NSMakeRect(0,538-height,564,height)];
        card.wantsLayer=YES;card.layer.cornerRadius=14;
        card.layer.backgroundColor=[ivory() colorWithAlphaComponent:.7].CGColor;
        [v addSubview:card];[_cards addObject:card];
        for(NSString *row in rows){
            NSArray *items=[row componentsSeparatedByString:@"|"];NSString *key=items[0];
            NSTextField *label=[NSTextField labelWithString:tr(items[1])];label.frame=NSMakeRect(15,y+3,180,22);
            fitControl(label,label.stringValue);[v addSubview:label];
            NSControl *c;
            if([key isEqual:@"volume"]){
                c=[CharmSlider sliderWithValue:1 minValue:0 maxValue:1 target:self action:@selector(volumeChanged:)];
                _volumeText=[NSTextField labelWithString:@"100%"];_volumeText.frame=NSMakeRect(492,0,60,23);
                _volumeText.alignment=NSTextAlignmentRight;[v addSubview:_volumeText];
            }else if(items.count==3)c=[CharmToggle checkboxWithTitle:@"" target:nil action:NULL];
            else if(items.count>3){
                NSPopUpButton *popup=[CharmChoice new];
                for(int i=2;i<items.count;i++)[popup addItemWithTitle:tr(items[i])];c=popup;
            }else c=([key isEqual:@"key"] || [key isEqual:@"speechKey"])?[NSSecureTextField new]:[NSTextField textFieldWithString:@""];
            c.frame=NSMakeRect(199,y,350,31);c.accessibilityLabel=label.stringValue;
            if([c isKindOfClass:NSTextField.class]){
                NSTextField *field=(id)c;
                StarField *host=[[StarField alloc] initWithFrame:c.frame];
                field.frame=NSMakeRect(12,5,326,21);
                field.usesSingleLineMode=YES;field.bezeled=NO;field.bordered=NO;field.drawsBackground=NO;
                field.font=panelFont(largeType?15:14);field.textColor=plum();
                [host addSubview:field];[host bind:field dark:NO];[v addSubview:host];
            }else{
                if([c isKindOfClass:NSSlider.class])c.frame=NSMakeRect(199,y,282,31);
                if([c isKindOfClass:CharmToggle.class])c.frame=NSMakeRect(508,y,42,31);
                [v addSubview:c];
            }
            if([key isEqual:@"agentPersona"])[(NSTextField *)c setEditable:NO];
            _labels[key]=label;_fields[key]=c;y-=40;
            if([key isEqual:@"voice"] || [key isEqual:@"discord"] || [key isEqual:@"agentEnabled"]){c.target=self;c.action=@selector(changed:);}
        }
    }
    [NSNotificationCenter.defaultCenter addObserver:self selector:@selector(addressEdited:) name:NSControlTextDidChangeNotification object:_fields[@"url"]];
    [NSNotificationCenter.defaultCenter addObserver:self selector:@selector(speechAddressEdited:) name:NSControlTextDidChangeNotification object:_fields[@"voiceUrl"]];
    [_fields[@"protocol"] setTarget:self];[_fields[@"protocol"] setAction:@selector(addressEdited:)];
    for(NSString *field in @[@"reference",@"voiceUrl"])
        [NSNotificationCenter.defaultCenter addObserver:self selector:@selector(referenceEdited:) name:NSControlTextDidChangeNotification object:_fields[field]];
    _systemLanguage=[CharmChoice new];
    NSDictionary *native=@{@"zh":@"中文",@"en":@"English",@"ja":@"日本語",@"ko":@"한국어",@"fr":@"Français",@"de":@"Deutsch"};
    for(NSString *lang in @[@"zh",@"en",@"ja",@"ko",@"fr",@"de"]){
        [_systemLanguage addItemWithTitle:native[lang]];
        _systemLanguage.lastItem.representedObject=lang;
    }
    _systemLanguage.target=self;_systemLanguage.action=@selector(languageChanged:);
    [pages[1] addSubview:_systemLanguage];
    NSMutableArray *presets=[NSMutableArray new];_presets=presets;
    for(int i=0;i<2;i++){
        NSButton *b=[StarButton buttonWithTitle:i?@"Anthropic":@"Ollama" target:self action:@selector(preset:)];
        b.title=tr(i?@"Use Anthropic":@"Use Ollama");
        b.frame=NSMakeRect(0,0,260,32);b.tag=i;[pages[0] addSubview:b];[presets addObject:b];
    }
    for(NSView *page in pages)for(NSView *v in page.subviews)petalControl(v);
    _status.toolTip=nil;_status.textColor=accent();_status.font=roundFont(12,NSFontWeightMedium);
    _useLocalPersona=[StarButton buttonWithTitle:tr(@"Use local persona") target:self action:@selector(apply:)];
    _useLocalPersona.identifier=@"personaLocal";[pages[0] addSubview:_useLocalPersona];
    _useAgentPersona=[StarButton buttonWithTitle:tr(@"Use Agent persona") target:self action:@selector(apply:)];
    _useAgentPersona.identifier=@"personaAgent";[pages[0] addSubview:_useAgentPersona];
    [self tab:nil];
    return self;
}
-(void)update:(NSDictionary *)data mode:(int)mode {
    if(mode!=2 && !_panel.visible)return;
    _personaConflict=[data[@"personaConflict"] isKindOfClass:NSDictionary.class];
    [_fields[@"agentPersona"] setStringValue:_personaConflict?(data[@"personaConflict"][@"agent"]?:@""):@""];
    if(mode==6){
        if([[_fields[@"persona"] stringValue] isEqual:_loadedPersona]){
            _loadedPersona=data[@"persona"]?:@"";[_fields[@"persona"] setStringValue:_loadedPersona];
        }
        [self layoutFields];return;
    }
    if(mode==3){
        _status.stringValue=tr(data[@"message"]);_status.toolTip=_status.stringValue;
        if(_tabs.selectedSegment==0)_connectionDetails=YES;
        if(_tabs.selectedSegment==1)_speechDetails=YES;
        [self layoutFields];return;
    }
    if(!_original || mode==4){
        _original=data[@"options"];
        for(NSString *key in _fields){
            NSControl *c=_fields[key];id value=_original[key]?:data[key];
            if(!value || value==NSNull.null)continue;
            if([c isKindOfClass:NSPopUpButton.class])[(NSPopUpButton *)c selectItemAtIndex:[value integerValue]];
            else if([c isKindOfClass:NSButton.class])[(NSButton *)c setState:[value boolValue]];
            else if([c isKindOfClass:NSSlider.class])c.doubleValue=[value doubleValue];
            else c.stringValue=[value description];
        }
        _loadedPersona=data[@"persona"]?:@"";
        [_fields[@"key"] setStringValue:@""];
        [_fields[@"speechKey"] setStringValue:@""];
        [_fields[@"forgetSpeech"] setState:NSControlStateValueOff];
        [_fields[@"key"] setPlaceholderString:[data[@"connected"] boolValue]?@"••••••••":@""];
        [_fields[@"speechKey"] setPlaceholderString:[data[@"speechConnected"] boolValue]?@"••••••••":@""];
        _status.stringValue=mode==4?tr(@"Saved"):@"";_status.toolTip=nil;
    }
    if(mode==4)[self layoutFields];
    if(mode==2){
        _tabs.selectedSegment=MAX(0,MIN(2,[data[@"tab"] integerValue]));[self tab:nil];
        _panel.title=[NSString stringWithFormat:@"%@ · %@",tr(@"Chat settings"),data[@"title"]];
        preparePanel(_panel,@"chatSettings");
        if(!_panel.visible)_resumeChat=chatPanel.panel.visible;
        [chatPanel.panel orderOut:nil];
        [NSApp activateIgnoringOtherApps:YES];[_panel makeKeyAndOrderFront:nil];
    }
}
@end
static DialogueSettings *dialogueSettings;
