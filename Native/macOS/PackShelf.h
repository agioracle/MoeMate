static NSMenuItem *menuSource(NSMenu *tree,NSString *identifier);
static NSString *bindingForActor(NSString *actor){
    if(![actor hasPrefix:@"select:"])return nil;
    return menuStats[@"portraits"][actor][@"binding"]?:[actor substringFromIndex:7].lowercaseString;
}
static NSString *packKind(NSString *key){
    return tr(@{@"model":@"VRM",@"motion":@"VRMA",@"voice":@"WAV",@"garment":@"GLB · Clothing",@"accessory":@"GLB · Accessory"}[key]?:key);
}
@interface PackShelf : NSObject
@property(nonatomic,strong) PetalPanel *window;
@property(nonatomic,strong) NSView *page;
@property(nonatomic,strong) NSDictionary *pendingRequest,*bundleInput,*receipt;
@property(nonatomic,copy) NSString *requestToken;
@property(nonatomic,strong) NSDictionary *db,*review,*facts;
@property(nonatomic,strong) NSMutableDictionary<NSString *,NSTextField *> *fields;
@property(nonatomic,strong) CharmChoice *kind,*choice;
@property(nonatomic,strong) NSButton *rights;
@property(nonatomic,strong) NSTextField *feedback;
@property(nonatomic,copy) NSString *source,*root,*screen,*selected,*pending;
@property(nonatomic,copy) dispatch_block_t restore;
@property(nonatomic) BOOL working;
-(void)open:(dispatch_block_t)back;
-(void)render:(NSString *)name;
-(void)run:(NSDictionary *)op;
-(void)finish:(NSDictionary *)reply error:(NSString *)error op:(NSDictionary *)op;
@end
static PackShelf *shelf;
@implementation PackShelf
-(NSButton *)button:(NSString *)title action:(NSString *)op in:(NSView *)host frame:(NSRect)frame {
    NSButton *b=[StarButton buttonWithTitle:tr(title) target:self action:@selector(press:)];
    b.identifier=op;b.frame=frame;petalControl(b);fitControl(b,b.title);[host addSubview:b];return b;
}
-(void)open:(dispatch_block_t)back {
    if(_working){[_window makeKeyAndOrderFront:nil];return;}
    if(!_window){
        _window=[[PetalPanel alloc] initWithContentRect:NSMakeRect(0,0,482,624) styleMask:NSWindowStyleMaskTitled|NSWindowStyleMaskClosable backing:NSBackingStoreBuffered defer:NO];
        _window.releasedWhenClosed=NO;_window.hidesOnDeactivate=NO;_window.level=NSFloatingWindowLevel;
        ((PetalBackdrop *)_window.contentView).symbol=3;
        _feedback=clockLabel(_window.contentView,@"",NSMakeRect(26,13,428,24),13);
    }
    _restore=back;_root=[[menuStats[@"portraitFolder"] stringByDeletingLastPathComponent] stringByAppendingPathComponent:@"Packs"];
    _db=nil;[self render:@"list"];[_window makeKeyAndOrderFront:nil];[self run:@{@"op":@"list"}];
}
-(void)message:(NSString *)text{
    _feedback.stringValue=text?:@"";_feedback.toolTip=text;
}
-(void)run:(NSDictionary *)op{
    if(_working || !_root.length)return;
    _working=YES;[self message:tr(@"Loading…")];
    NSMutableDictionary *request=[op mutableCopy];request[@"root"]=_root;request[@"revision"]=_db[@"revision"];
    _page.hidden=YES;
    _requestToken=NSUUID.UUID.UUIDString;_pendingRequest=op;
    request[@"nonce"]=_requestToken;
    NSData *data=[NSJSONSerialization dataWithJSONObject:request options:0 error:nil];
    queue([@"catalog:" stringByAppendingString:[[NSString alloc] initWithData:data encoding:NSUTF8StringEncoding]]);
}
-(void)finish:(NSDictionary *)reply error:(NSString *)error op:(NSDictionary *)op{
    NSString *verb=op[@"op"];
    self.working=NO;self.page.hidden=NO;
    if(!reply){
        NSString *reason=tr(@"Invalid pack");
        if([error containsString:@"missing dependency"])reason=[NSString stringWithFormat:@"%@ · %@",tr(@"Dependencies"),[error componentsSeparatedByString:@" "].lastObject];
        else if([error containsString:@"disabled dependency"] || [error containsString:@"wrong scene"])reason=tr(@"Required by another pack");
        else if([error containsString:@"catalog changed"])reason=tr(@"Reload packs");
        else if([error containsString:@"package changed"])reason=tr(@"File changed. Import again.");
        else if([error containsString:@"signature"] || [error containsString:@"signed source"] || [error containsString:@"publisher changed"])reason=tr(@"Check publisher key");
        [self message:reason];self.feedback.toolTip=error;
        if([NSProcessInfo.processInfo.arguments containsObject:@"-packCheck"])NSLog(@"PackRejected %@",error);
        return;
    }
    if([verb isEqual:@"probe"]){
        self.facts=reply;[self render:@"probe"];
    }else if([verb isEqual:@"bundle"]){
        self.bundleInput=op;self.receipt=reply;[self render:@"bundle"];
    }else if([verb isEqual:@"review"]){
        self.review=reply[@"manifest"];self.facts=reply[@"facts"];[self render:@"review"];
    }else if([verb isEqual:@"inspect"]){
        self.facts=reply;[self render:@"create"];
    }else if([verb isEqual:@"export"]){
        self.source=op[@"output"];[self run:@{@"op":@"review",@"path":self.source}];return;
    }else{
        self.db=reply;
        if(![verb isEqual:@"list"])queue(@"pack:reload");
        [self render:@"list"];
    }
    [self message:tr(@"Ready")];
    if([NSProcessInfo.processInfo.arguments containsObject:@"-packCheck"])NSLog(@"PackOK %@ count=%lu",verb,(unsigned long)[self.db[@"packs"] count]);
}
-(void)list {
    [self button:@"Import" action:@"import" in:_page frame:NSMakeRect(0,482,126,40)];
    [self button:@"Create pack" action:@"new" in:_page frame:NSMakeRect(136,482,159,40)];
    [self button:@"Reload packs" action:@"list" in:_page frame:NSMakeRect(305,482,133,40)];
    NSArray *rows=_db[@"packs"];
    [self button:@"Signed folder…" action:@"publisher" in:_page frame:NSMakeRect(0,434,207,36)];
    if([_db[@"rollback"] boolValue])[self button:@"Undo changes" action:@"rollback" in:_page frame:NSMakeRect(255,434,180,34)];
    if(_db && ![_db[@"schema"] integerValue]){
        [self button:@"Migrate catalog" action:@"migrate" in:_page frame:NSMakeRect(76,225,286,44)];return;
    }
    if(!rows.count){clockLabel(_page,tr(@"No packs installed"),NSMakeRect(12,202,412,32),16).alignment=NSTextAlignmentCenter;return;}
    NSScrollView *scroll=[[NSScrollView alloc] initWithFrame:NSMakeRect(0,0,438,421)];
    scroll.hasVerticalScroller=YES;scroll.autohidesScrollers=YES;scroll.scrollerStyle=NSScrollerStyleOverlay;scroll.drawsBackground=NO;
    NSView *body=[[NSView alloc] initWithFrame:NSMakeRect(0,0,430,MAX(421,rows.count*84))];
    CGFloat y=NSHeight(body.frame);
    for(NSDictionary *m in rows){
        y-=84;NSView *row=clockCard(body,NSMakeRect(1,y+6,428,76));
        clockLabel(row,m[@"id"],NSMakeRect(14,39,214,25),16);
        NSString *info=[NSString stringWithFormat:@"%@ · %@ · %@",packKind(m[@"kind"]),m[@"version"],m[@"author"]];
        clockLabel(row,info,NSMakeRect(14,11,212,22),13);
        NSString *key=m[@"id"];
        BOOL on=[m[@"enabled"] boolValue];
        [self button:on?@"Disable":@"Enable" action:[(on?@"disable:":@"enable:") stringByAppendingString:key] in:row frame:NSMakeRect(230,20,85,36)];
        [self button:@"Details" action:[@"detail:" stringByAppendingString:key] in:row frame:NSMakeRect(320,20,95,36)];
    }
    scroll.documentView=body;[_page addSubview:scroll];[body scrollPoint:NSMakePoint(0,NSHeight(body.frame)-421)];
}
-(void)collection {
    NSArray *items=_receipt[@"items"];
    NSString *fingerprint=[_receipt[@"publisher"] isKindOfClass:NSDictionary.class]?_receipt[@"publisher"][@"key"]:nil;
    clockLabel(_page,[NSString stringWithFormat:@"%@   ·   %lu",tr(@"Review pack"),(unsigned long)items.count],NSMakeRect(4,482,432,36),19);
    NSString *subtitle=fingerprint?[NSString stringWithFormat:@"SHA-256  %@…%@",[fingerprint substringToIndex:16],[fingerprint substringFromIndex:48]]:tr(@"Local files");
    clockLabel(_page,subtitle,NSMakeRect(4,450,430,26),13).toolTip=fingerprint?:subtitle;
    NSScrollView *scroll=[[NSScrollView alloc] initWithFrame:NSMakeRect(0,105,438,338)];
    scroll.hasVerticalScroller=YES;scroll.autohidesScrollers=YES;scroll.drawsBackground=NO;
    NSView *body=[[NSView alloc] initWithFrame:NSMakeRect(0,0,418,MAX(338,items.count*112))];
    CGFloat y=NSHeight(body.frame);
    for(NSDictionary *change in items){
        y-=112;
        NSDictionary *m=change[@"manifest"];
        NSView *card=clockCard(body,NSMakeRect(0,y+4,417,104));
        NSString *v=[change[@"old"] length]?[NSString stringWithFormat:@"%@ → %@",change[@"old"],m[@"version"]]:m[@"version"];
        clockLabel(card,[NSString stringWithFormat:@"%@   ·   %@",m[@"id"],v],NSMakeRect(12,68,396,25),16);
        NSString *meta=[NSString stringWithFormat:@"%@ · %@ · %@",packKind(m[@"kind"]),m[@"author"],m[@"license"]];
        clockLabel(card,meta,NSMakeRect(12,40,396,24),14).toolTip=meta;
        NSMutableArray *deps=[NSMutableArray new];
        for(NSString *key in m[@"requires"])[deps addObject:[NSString stringWithFormat:@"%@ ≥ %@",key,m[@"requires"][key]]];
        NSString *info=[NSString stringWithFormat:@"%@   ·   %@ %@",m[@"source"],tr(@"Dependencies"),deps.count?[deps componentsJoinedByString:@", "]:@"—"];
        clockLabel(card,info,NSMakeRect(12,12,396,23),13).toolTip=info;
    }
    scroll.documentView=body;[_page addSubview:scroll];[body scrollPoint:NSMakePoint(0,NSHeight(body.frame)-338)];
    if(!items.count){clockLabel(_page,tr(@"No changes"),NSMakeRect(10,243,418,32),16).alignment=NSTextAlignmentCenter;return;}
    _rights=[NSButton checkboxWithTitle:tr(@"Allow listed packs") target:nil action:NULL];
    _rights.frame=NSMakeRect(4,59,430,34);petalControl(_rights);[_page addSubview:_rights];
    [self button:@"Cancel" action:@"cancel" in:_page frame:NSMakeRect(1,4,196,42)];
    [self button:@"Apply" action:@"installSet" in:_page frame:NSMakeRect(224,4,209,42)];
}
-(void)choosePublisher {
    NSOpenPanel *source=[NSOpenPanel openPanel];source.canChooseDirectories=YES;source.canChooseFiles=NO;
    source.message=tr(@"Signed folder…");modal=YES;
    [source beginSheetModalForWindow:_window completionHandler:^(NSModalResponse r){
        if(r!=NSModalResponseOK){modal=NO;return;}
        NSString *index=[source.URL URLByAppendingPathComponent:@"index.json"].path;
        NSOpenPanel *key=[NSOpenPanel openPanel];key.message=tr(@"Trusted public key");
        key.allowedContentTypes=@[[UTType typeWithFilenameExtension:@"pem"]];
        [key beginSheetModalForWindow:self.window completionHandler:^(NSModalResponse choice){
            modal=NO;
            if(choice==NSModalResponseOK)[self run:@{@"op":@"bundle",@"index":index,@"trust":key.URL.path}];
        }];
    }];
}
-(void)preview {
    NSView *card=clockCard(_page,NSMakeRect(0,391,438,130));
    NSImageView *image=[[NSImageView alloc] initWithFrame:NSMakeRect(10,8,136,114)];
    image.image=[[NSImage alloc] initWithData:[[NSData alloc] initWithBase64EncodedString:_facts[@"preview"] options:0]];
    image.imageScaling=NSImageScaleProportionallyUpOrDown;[card addSubview:image];
    NSString *label=_facts[@"format"]?:packKind(_facts[@"kind"]);
    clockLabel(card,[NSString stringWithFormat:@"%@   ·   %.2f MiB",label,[_facts[@"bytes"] doubleValue]/1048576],NSMakeRect(157,88,267,27),17);
    NSString *info=_facts[@"rate"]?[NSString stringWithFormat:@"%@ Hz · %@ s",_facts[@"rate"],_facts[@"duration"]]:
        _facts[@"animations"]?[NSString stringWithFormat:@"VRMA × %@",_facts[@"animations"]]:
        [NSString stringWithFormat:@"△ %@   ·   %@ %@",_facts[@"triangles"],tr(@"Meshes"),_facts[@"meshes"]];
    if(_facts[@"rules"])info=[NSString stringWithFormat:@"%@ WAV · %@ %@",_facts[@"files"],_facts[@"rules"],tr(@"Event")];
    clockLabel(card,info,NSMakeRect(157,54,270,25),14);
    NSString *detail=_facts[@"bones"]?[NSString stringWithFormat:@"%@ %@ · %@ %@",tr(@"Bones"),_facts[@"bones"],tr(@"Springs"),_facts[@"springs"]]:_source.lastPathComponent;
    clockLabel(card,detail,NSMakeRect(157,21,264,24),14);
}
-(void)detail:(BOOL)reviewing {
    NSArray *rows=_db[@"packs"];
    NSDictionary *existing=nil;
    for(NSDictionary *m in rows)if([m[@"id"] isEqual:reviewing?_review[@"id"]:_selected])existing=m;
    NSDictionary *m=reviewing?_review:existing;
    if(!m){[self render:@"list"];return;}
    if(reviewing)[self preview];
    CGFloat top=reviewing?345:478;
    NSString *version=existing && reviewing?[NSString stringWithFormat:@"%@ → %@",existing[@"version"],m[@"version"]]:m[@"version"];
    clockLabel(_page,[NSString stringWithFormat:@"%@   ·   %@",m[@"id"],version],NSMakeRect(4,top,425,32),19);
    NSArray *labels=@[@"Type",@"Author",@"Source",@"License",@"Dependencies"];
    NSMutableArray *deps=[NSMutableArray new];
    for(NSString *key in m[@"requires"])[deps addObject:[NSString stringWithFormat:@"%@ ≥ %@",key,m[@"requires"][key]]];
    NSArray *values=@[packKind(m[@"kind"]),m[@"author"],m[@"source"],m[@"license"],deps.count?[deps componentsJoinedByString:@", "]:@"—"];
    for(int i=0;i<5;i++){
        CGFloat y=top-44*(i+1);
        clockLabel(_page,tr(labels[i]),NSMakeRect(6,y,110,25),14).textColor=accent();
        clockLabel(_page,values[i],NSMakeRect(119,y,314,25),15).toolTip=values[i];
    }
    if(reviewing){
        _pending=existing?@"update":@"install";
        _rights=[NSButton checkboxWithTitle:tr(@"Allow this content type") target:nil action:NULL];
        _rights.frame=NSMakeRect(5,64,430,36);petalControl(_rights);[_page addSubview:_rights];
        [self button:existing?@"Update pack":@"Install pack" action:@"commit" in:_page frame:NSMakeRect(231,4,204,42)];
        [self button:@"Cancel" action:@"cancel" in:_page frame:NSMakeRect(0,4,200,42)];return;
    }
    NSUInteger index=[rows indexOfObject:existing];
    BOOL global=[m[@"scene"] isEqual:@"all"];
    NSString *actor=menuStats[@"currentKey"];
    BOOL matches=global || [bindingForActor(actor) isEqual:m[@"scene"]];
    NSString *bound=m[@"scene"];
    for(NSMenuItem *item in menuSource(menu,@"Characters").submenu.itemArray)
        if([item.representedObject isKindOfClass:NSString.class] && [bindingForActor(item.representedObject) isEqual:bound]){bound=item.title;break;}
    clockLabel(_page,global?tr(@"All characters"):bound,NSMakeRect(6,207,425,26),14).toolTip=m[@"scene"];
    [self button:@"↑" action:@"up" in:_page frame:NSMakeRect(1,144,68,42)].enabled=index>0;
    [self button:@"↓" action:@"down" in:_page frame:NSMakeRect(77,144,68,42)].enabled=index+1<rows.count;
    [self button:global?@"Only this character":@"All characters" action:@"bind" in:_page frame:NSMakeRect(153,144,282,42)].enabled=![m[@"kind"] isEqual:@"model"] && (!global || [actor hasPrefix:@"select:"]);
    [self button:@"Remove" action:@"remove" in:_page frame:NSMakeRect(1,18,172,44)];
    [self button:@"Apply" action:@"apply" in:_page frame:NSMakeRect(185,18,250,44)].enabled=matches && [m[@"enabled"] boolValue];
}
-(void)creator {
    [self preview];_fields=[NSMutableDictionary new];
    NSArray *labels=@[@"Pack ID",@"Version",@"Author",@"Source",@"License"];
    NSArray *keys=@[@"id",@"version",@"author",@"source",@"license"];
    for(int i=0;i<5;i++){
        CGFloat y=342-i*47;
        clockLabel(_page,tr(labels[i]),NSMakeRect(4,y+5,107,26),14);
        StarField *field=[[StarField alloc] initWithFrame:NSMakeRect(117,y,315,37)];
        NSTextField *f=[NSTextField textFieldWithString:i==1?@"1.0.0":@""];
        f.frame=NSMakeRect(10,7,294,24);f.placeholderString=i==0?@"studio.example":tr(labels[i]);
        f.accessibilityLabel=tr(labels[i]);f.usesSingleLineMode=YES;f.bezeled=NO;f.drawsBackground=NO;f.font=panelFont(15);f.textColor=plum();
        [field addSubview:f];[field bind:f dark:NO];[_page addSubview:field];_fields[keys[i]]=f;
    }
    _choice=nil;
    BOOL voice=[_facts[@"kind"] isEqual:@"voice"] && !_facts[@"rules"];
    if(voice || [_facts[@"kind"] isEqual:@"accessory"]){
        clockLabel(_page,tr(voice?@"Event":@"Anchor"),NSMakeRect(5,113,106,25),14);
        _choice=[[CharmChoice alloc] initWithFrame:NSMakeRect(117,106,315,37) pullsDown:NO];
        [_choice addItemsWithTitles:[(voice?@"hello head hand left right shoulder drag release food toy sleep wake dance seat walk idle bubbleOpen bubbleClose randomStream alarm alarmStream chat chatStream minecraft minecraftStream menuStartup menuOpen menuClose menuButton menuToggle menuSlider menuDropdown":@"Head Neck Chest Spine Hips LeftHand RightHand LeftFoot RightFoot LeftShoulder RightShoulder") componentsSeparatedByString:@" "]];[_page addSubview:_choice];
    }
    _rights=[NSButton checkboxWithTitle:tr(@"I have permission to export this file") target:nil action:NULL];
    _rights.frame=NSMakeRect(4,58,430,36);petalControl(_rights);[_page addSubview:_rights];
    [self button:@"Cancel" action:@"cancel" in:_page frame:NSMakeRect(1,4,186,42)];
    [self button:@"Export pack" action:@"export" in:_page frame:NSMakeRect(202,4,231,42)];
}
-(void)render:(NSString *)name {
    _screen=name;
    [_page removeFromSuperview];_page=[[NSView alloc] initWithFrame:NSMakeRect(22,43,438,523)];[_window.contentView addSubview:_page];
    _window.title=tr([name isEqual:@"create"] || [name isEqual:@"new"]?@"Create pack":[name isEqual:@"review"]?@"Review pack":@"Content packs");
    __weak PackShelf *weak=self;
    _window.returnAction=^{PackShelf *owner=weak;if(!owner)return;
        if([name isEqual:@"list"]){if(owner.restore)owner.restore();}
        else{[owner render:@"list"];[owner.window makeKeyAndOrderFront:nil];}
    };
    [self message:@""];
    if([name isEqual:@"list"])[self list];
    else if([name isEqual:@"bundle"])[self collection];
    else if([name isEqual:@"probe"]){
        NSView *card=clockCard(_page,NSMakeRect(0,261,435,223));
        clockLabel(card,_facts[@"name"],NSMakeRect(15,172,395,32),17);
        clockLabel(card,[NSString stringWithFormat:@"%@ · %.2f MiB · × %@",_facts[@"format"],[_facts[@"bytes"] doubleValue]/1048576,_facts[@"count"]],NSMakeRect(15,124,396,28),15);
        clockLabel(card,tr(@"Inspect only"),NSMakeRect(15,78,396,28),15).textColor=accent();
        if([_facts[@"executable"] boolValue])clockLabel(card,tr(@"Script or prefab"),NSMakeRect(15,33,396,28),14);
        [self button:@"Back" action:@"cancel" in:_page frame:NSMakeRect(103,184,230,41)];
    }
    else if([name isEqual:@"detail"] || [name isEqual:@"review"])[self detail:[name isEqual:@"review"]];
    else if([name isEqual:@"create"])[self creator];
    else{
        NSArray *titles=@[@"VRM",@"VRMA",@"GLB · Accessory",@"GLB · Clothing",@"WAV / voices.json"];
        NSArray *keys=@[@"model",@"motion",@"accessory",@"garment",@"voice"];
        for(int i=0;i<5;i++)[self button:titles[i] action:[@"pick:" stringByAppendingString:keys[i]] in:_page frame:NSMakeRect(21,428-i*86,396,60)];
    }
}
-(void)loadFile:(NSString *)path kind:(NSString *)kind {
    _source=path;
    if(!kind.length && ![path.pathExtension.lowercaseString isEqual:@"moepack"]){
        [self run:@{@"op":@"probe",@"path":path}];return;
    }
    [self run:@{@"op":kind.length?@"inspect":@"review",@"path":path,@"kind":kind?:@""}];
}
-(void)exportTo:(NSString *)path {
    if(!_rights.state){[self message:tr(@"I have permission to export this file")];return;}
    NSMutableDictionary *op=[@{@"op":@"export",@"kind":_facts[@"kind"],@"expected":_facts[@"sha256"],@"rights":@YES,@"path":_source,@"output":path} mutableCopy];
    for(NSString *key in _fields)op[key]=_fields[key].stringValue;
    if(_choice)op[[_facts[@"kind"] isEqual:@"voice"]?@"event":@"bone"]=_choice.titleOfSelectedItem;
    [self run:op];
}
-(void)press:(NSButton *)button {
    if(_working)return;
    NSArray *parts=[button.identifier componentsSeparatedByString:@":"];
    NSString *op=parts.firstObject,*key=parts.count>1?parts.lastObject:_selected;
    if([op isEqual:@"cancel"]){[self render:@"list"];return;}
    if([op isEqual:@"detail"] || [op isEqual:@"new"]){_selected=key;[self render:op];return;}
    if([op isEqual:@"apply"]){queue([@"pack:" stringByAppendingString:key]);return;}
    if([op isEqual:@"publisher"]){[self choosePublisher];return;}
    if([op isEqual:@"installSet"]){
        if(!_rights.state){[self message:tr(@"Allow listed packs")];return;}
        NSMutableDictionary *apply=[_bundleInput mutableCopy];
        apply[@"op"]=@"bundleCommit";apply[@"allow"]=@YES;apply[@"receipt"]=_receipt;
        [self run:apply];return;
    }
    if([op isEqual:@"commit"]){
        if(!_rights.state){[self message:tr(@"Allow this content type")];return;}
        [self run:@{@"op":_pending,@"manifest":_review,@"path":_source,@"grant":_review[@"kind"]}];return;
    }
    if([op isEqual:@"export"]){
        if(!_rights.state){[self message:tr(@"I have permission to export this file")];return;}
        NSSavePanel *panel=[NSSavePanel savePanel];panel.allowedContentTypes=@[[UTType typeWithFilenameExtension:@"moepack"]];
        panel.nameFieldStringValue=@"content.moepack";modal=YES;
        [panel beginSheetModalForWindow:_window completionHandler:^(NSModalResponse r){
            modal=NO;if(r==NSModalResponseOK)[self exportTo:panel.URL.path];
        }];return;
    }
    if([op isEqual:@"import"] || [op isEqual:@"pick"]){
        NSString *kind=[op isEqual:@"pick"]?key:@"";
        NSString *ext=@{@"model":@"vrm",@"motion":@"vrma",@"voice":@"wav",@"accessory":@"glb",@"garment":@"glb"}[kind]?:@"moepack";
        NSOpenPanel *panel=[NSOpenPanel openPanel];panel.allowedContentTypes=[kind isEqual:@"voice"]?@[UTTypeJSON,[UTType typeWithFilenameExtension:ext]]:@[[UTType typeWithFilenameExtension:ext]];
        if(!kind.length){
            NSMutableArray *types=[panel.allowedContentTypes mutableCopy];
            for(NSString *suffix in @[@"me",@"unity3d",@"prefab",@"dlc"]){
                UTType *type=[UTType typeWithFilenameExtension:suffix];if(type)[types addObject:type];
            }
            panel.allowedContentTypes=types;
        }
        modal=YES;panel.allowsMultipleSelection=!kind.length;
        [panel beginSheetModalForWindow:_window completionHandler:^(NSModalResponse r){
            modal=NO;if(r!=NSModalResponseOK)return;
            if(panel.URLs.count>1)[self run:@{@"op":@"bundle",@"paths":[panel.URLs valueForKey:@"path"]}];
            else [self loadFile:panel.URL.path kind:kind];
        }];return;
    }
    if([op isEqual:@"remove"] || [op isEqual:@"rollback"]){
        NSAlert *ask=[NSAlert new];ask.messageText=[op isEqual:@"remove"]?key:tr(@"Undo changes");
        [ask addButtonWithTitle:tr(@"Cancel")];[ask addButtonWithTitle:tr([op isEqual:@"remove"]?@"Remove":@"Undo")];
        modal=YES;[ask beginSheetModalForWindow:_window completionHandler:^(NSModalResponse r){
            modal=NO;if(r==NSAlertSecondButtonReturn)[self run:@{@"op":op,@"id":key?:@""}];
        }];return;
    }
    NSMutableDictionary *request=[@{@"op":op,@"id":key?:@""} mutableCopy];
    if([op isEqual:@"up"] || [op isEqual:@"down"] || [op isEqual:@"bind"]){
        NSArray *rows=_db[@"packs"];NSUInteger i=[[rows valueForKey:@"id"] indexOfObject:key];if(i==NSNotFound)return;
        if([op isEqual:@"bind"]){
            NSString *actor=menuStats[@"currentKey"];
            if([rows[i][@"scene"] isEqual:@"all"] && ![actor hasPrefix:@"select:"])return;
            request[@"value"]=[rows[i][@"scene"] isEqual:@"all"]?bindingForActor(actor):@"all";
        }else{
            request[@"op"]=@"move";request[@"value"]=@((NSInteger)i+([op isEqual:@"up"]?-1:1));
        }
    }
    [self run:request];
}
@end

void MMCatalogReply(const char *nonce,const char *json,const char *error){
    NSString *token=@(nonce),*reason=error?@(error):nil;
    NSDictionary *reply=json?[NSJSONSerialization JSONObjectWithData:[@(json) dataUsingEncoding:NSUTF8StringEncoding] options:0 error:nil]:nil;
    mainCall(^{
        if(![shelf.requestToken isEqual:token]){if(reply[@"packs"])queue(@"pack:reload");return;}
        NSDictionary *op=shelf.pendingRequest;
        shelf.pendingRequest=nil;shelf.requestToken=nil;
        if([NSProcessInfo.processInfo.arguments containsObject:@"-packCheck"])NSLog(@"ManagedCatalog %@",op[@"op"]);
        [shelf finish:reply error:reason op:op];
    });
}
