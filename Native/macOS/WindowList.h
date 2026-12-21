-(LibraryAction *)windowButton:(NSString *)title command:(NSString *)command frame:(NSRect)frame body:(NSView *)body {
    LibraryAction *button=[LibraryAction buttonWithTitle:title target:self action:@selector(activate:)];
    GardenItem *item=[GardenItem new];item.representedObject=command;
    button.row=item;button.bordered=NO;button.wantsLayer=YES;button.tag=_rows.count;
    button.frame=frame;button.accessibilityLabel=title;button.toolTip=title;
    [body addSubview:button];[_rows addObject:button];
    return button;
}
-(void)windowPortrait:(NSString *)key body:(NSView *)body y:(CGFloat)y {
    AvatarMedallion *portrait=[[AvatarMedallion alloc] initWithFrame:NSMakeRect(10,y+5,50,50)];
    [body addSubview:portrait];[portrait load:key path:menuStats[@"portraits"][key][@"file"]];
}
-(void)drawWindows:(CGFloat)offset {
    NSArray *models=menuSource(menu,@"Characters").submenu.itemArray;
    CGFloat taken=pets.count?44+64*pets.count:0;
    CGFloat total=taken+54+64*models.count+(petError?32:0);
    [self layoutSheet:MIN(680,MAX(316,118+total))];
    _scroll.frame=NSMakeRect(26,24,456,NSHeight(_sheet.frame)-118);
    _heading.attributedStringValue=panelString(tr(@"Independent windows"),largeType?23:21,.6,292,gold());
    _heading.toolTip=tr(@"Independent windows");
    NSView *body=[[NSView alloc] initWithFrame:NSMakeRect(0,0,430,MAX(total,NSHeight(_scroll.bounds)))];
    NSString *prior=_cursor>=0 && _cursor<_rows.count?_rows[_cursor].row.representedObject:nil;
    _rows=[NSMutableArray new];CGFloat y=NSHeight(body.frame);
    if(petError){y-=32;menuText(body,petError,NSMakeRect(9,y,408,29),16,.3);}
    if(pets.count){
        y-=44;
        menuText(body,[NSString stringWithFormat:@"%@   %ld / %d",tr(@"Independent windows"),(long)pets.count,PetCapacity],NSMakeRect(8,y+7,412,28),19,.45);
        for(NSNumber *n in [pets.allKeys sortedArrayUsingSelector:@selector(compare:)]){
            PetProcess *p=pets[n];y-=64;menuBlock(body,y,60);[self windowPortrait:p.key body:body y:y];
            menuText(body,[NSString stringWithFormat:@"%@ · %@",n,p.name],NSMakeRect(67,y+17,140,26),16,0);
            if(!p.ready || p.closing)menuText(body,tr(@"Loading…"),NSMakeRect(210,y+17,132,26),14,0);
            NSArray *ops=@[@"show",@"home",@"close"];
            NSArray *titles=@[tr(@"Reveal"),tr(@"Reset"),tr(@"Close")];
            for(int j=0;j<3;j++){
                if(p.closing || (!p.ready && j!=2))continue;
                LibraryAction *b=[self windowButton:titles[j] command:[NSString stringWithFormat:@"pet:%@:%@",ops[j],n]
                    frame:NSMakeRect(210+j*72,y+12,68,36) body:body];
                b.accessibilityLabel=[NSString stringWithFormat:@"%@ · %@ %@",titles[j],n,p.name];
                if(j==1)b.toolTip=tr(@"Return to main screen");
            }
        }
    }
    y-=48;
    menuText(body,tr(pets.count>=PetCapacity?@"Window limit":@"Open in new window"),NSMakeRect(8,y+6,410,29),19,.4);
    for(NSMenuItem *model in models){
        NSString *key=model.representedObject;
        BOOL missing=[menuStats[@"portraits"][key][@"missing"] boolValue];
        y-=64;menuBlock(body,y,60);[self windowPortrait:key body:body y:y];
        NSString *name=[key isEqual:@"demo"]?(menuStats[@"builtinName"]?:@"Orbit"):model.title;
        NSString *file=[menuStats[@"portraits"][key][@"file"] lastPathComponent]?:tr(@"Built in");
        menuText(body,name,NSMakeRect(67,y+28,220,24),17,0);
        menuText(body,file,NSMakeRect(67,y+6,220,21),13,0);
        if(missing || pets.count>=PetCapacity || [menuStats[@"busy"] boolValue]){
            menuText(body,tr(missing?@"Missing":pets.count>=PetCapacity?@"Window limit":@"Loading…"),NSMakeRect(292,y+16,127,25),14,0);
            continue;
        }
        LibraryAction *b=[self windowButton:[@"＋ " stringByAppendingString:tr(@"New window")] command:[@"spawn:" stringByAppendingString:key] frame:NSMakeRect(294,y+11,125,38) body:body];
        b.accessibilityLabel=[NSString stringWithFormat:@"%@ · %@",tr(@"New window"),name];
    }
    _cursor=_rows.count?0:-1;
    for(WheelButton *b in _rows)if([b.row.representedObject isEqual:prior]){_cursor=b.tag;b.selected=YES;break;}
    _scroll.documentView=body;
    [body scrollPoint:NSMakePoint(0,MIN(offset,NSHeight(body.frame)-NSHeight(_scroll.bounds)))];
}
