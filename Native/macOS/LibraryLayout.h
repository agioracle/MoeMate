// QuickPanel owns navigation and keyboard focus for both the grid and its submenus.
-(void)drawLibrary:(NSView *)body items:(NSArray *)items offset:(CGFloat)offset refresh:(BOOL)refresh {
    BOOL busy=[menuStats[@"busy"] boolValue];
    NSArray *models=menuSource(menu,@"Characters").submenu.itemArray;
    NSString *last=_librarySelection;
    CGFloat h=MAX(NSHeight(_scroll.bounds),114+((models.count+1)/2)*204);
    body.frame=NSMakeRect(0,0,430,h);
    NSArray *actions=@[busy?@"Cancel import":@"Import VRM…",@"Character settings…    K",@"Manage library"];
    NSArray *titles=@[busy?tr(@"Cancel"):[@"＋ " stringByAppendingString:tr(@"Import VRM…")],tr(@"Character settings"),tr(@"Manage library")];
    for(NSInteger i=0;i<3;i++){
        NSMenuItem *item=menuSource(menu,actions[i]);
        LibraryAction *b=[LibraryAction buttonWithTitle:titles[i] target:self action:@selector(activate:)];
        b.frame=NSMakeRect(1+i*145,h-51,137,40);b.tag=i;b.row=item;b.bordered=NO;b.wantsLayer=YES;
        b.enabled=item && (!busy || !i);b.accessibilityLabel=b.title;
        [body addSubview:b];[_rows addObject:b];
    }
    menuText(body,[NSString stringWithFormat:@"%@   ·   %ld",tr(@"Characters"),(long)models.count],NSMakeRect(8,h-95,245,28),19,.6);
    if(busy){
        menuText(body,tr(@"Loading…"),NSMakeRect(294,h-93,128,23),14,.3);
        NSProgressIndicator *spin=[[NSProgressIndicator alloc] initWithFrame:NSMakeRect(268,h-89,16,16)];
        spin.style=NSProgressIndicatorStyleSpinning;spin.controlSize=NSControlSizeSmall;
        [body addSubview:spin];if(canAnimate())[spin startAnimation:nil];
    }
    if(!petNumber){
        NSString *title=tr(@"Independent windows");
        if(pets.count)title=[title stringByAppendingFormat:@"  ·  %ld",(long)pets.count];
        LibraryAction *manager=[self windowButton:title command:@"petWindows" frame:NSMakeRect(251,h-98,176,36) body:body];
        manager.hidden=busy;manager.enabled=!busy;
    }
    NSInteger active=0;
    for(NSInteger i=0;i<models.count;i++){
        NSMenuItem *item=models[i];
        NSString *key=item.representedObject;
        NSDictionary *info=menuStats[@"portraits"][key];
        BOOL missing=[info[@"missing"] boolValue],on=item.state==NSControlStateValueOn;
        AvatarCard *b=[AvatarCard buttonWithTitle:[key isEqual:@"demo"]?(menuStats[@"builtinName"]?:@"Orbit"):item.title target:self action:@selector(activate:)];
        b.tag=_rows.count;b.row=item;b.bordered=NO;b.wantsLayer=YES;
        b.enabled=!busy;
        b.frame=NSMakeRect((i%2)*218,h-298-(i/2)*204,212,196);
        NSString *file=[info[@"file"] lastPathComponent];
        b.summary=missing?tr(@"Locate VRM…"):on?tr(@"In use"):file?:tr(@"Built in");
        if(on)_librarySelection=key;
        b.accessibilityLabel=b.title;b.accessibilityValue=b.summary;b.toolTip=file?:item.title;
        b.portrait=[[AvatarMedallion alloc] initWithFrame:NSMakeRect(43,7,126,126)];
        b.portrait.wantsLayer=YES;[b addSubview:b.portrait];[b.portrait load:key path:missing?nil:info[@"file"]];
        [body addSubview:b];[_rows addObject:b];
        if(on && b.enabled)active=b.tag;
        if(on && refresh && !busy && ![last isEqual:key]){
            bloom(b,.97,.23);bloom(b.portrait,.84,.32);
        }
        else if(!refresh && i<6)bloom(b,.95,.15+.025*i);
    }
    _cursor=busy?-1:active;_scroll.documentView=body;
    [body scrollPoint:NSMakePoint(0,MIN(offset,h-NSHeight(_scroll.bounds)))];
    if(!busy && (!refresh || ![last isEqual:_librarySelection]))
        [_rows[active] scrollRectToVisible:_rows[active].bounds];
}
