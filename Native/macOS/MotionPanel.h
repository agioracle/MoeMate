// Use native selection and drag semantics with Starbell row and header painting.
@interface MotionRow : NSTableRowView
@end
@implementation MotionRow
-(NSBackgroundStyle)interiorBackgroundStyle{return NSBackgroundStyleNormal;}
-(void)drawSelectionInRect:(NSRect)dirty{
    NSRect r=NSInsetRect(self.bounds,2,1);
    pill(r,8,ink(0xffe8b9));starLine(r,8,ink(0xd9ac63));
    pill(NSMakeRect(5,6,3,NSHeight(r)-10),1.5,accent());
}
-(void)setSelected:(BOOL)selected{
    if(selected!=self.selected)starDissolve(self);
    [super setSelected:selected];
}
@end
@interface MotionHeader : NSTableHeaderCell
@end
@implementation MotionHeader
-(void)drawWithFrame:(NSRect)frame inView:(NSView *)view{
    [ink(0xe7deca) setFill];NSRectFill(frame);
    caption(self.stringValue,NSMakeRect(NSMinX(frame)+9,NSMidY(frame)-9,NSWidth(frame)-12,20),13,accent(),NSTextAlignmentLeft);
}
@end
static NSString *const motionType=@"org.moemate.motion-row";
@interface MotionPanel : NSObject<NSTableViewDelegate,NSTableViewDataSource>
@property(nonatomic,strong) NSPanel *panel;
@property(nonatomic,strong) NSTableView *table;
@property(nonatomic,strong) NSArray *rows;
@property(nonatomic,strong) NSPopUpButton *speed,*fade,*group,*layer;
@property(nonatomic,strong) NSButton *loop,*chain,*play,*toggle,*remove,*media,*clearMedia;
@property(nonatomic,strong) NSTextField *caption,*mediaName;
@property(nonatomic) NSInteger next;
@property(nonatomic,strong) StarDisclosure *more;
@end
@implementation MotionPanel
-(NSTableRowView *)tableView:(NSTableView *)table rowViewForRow:(NSInteger)index{
    MotionRow *row=[table makeViewWithIdentifier:@"starRow" owner:self];
    if(!row){row=[MotionRow new];row.identifier=@"starRow";row.wantsLayer=YES;}
    return row;
}
-(NSView *)tableView:(NSTableView *)table viewForTableColumn:(NSTableColumn *)column row:(NSInteger)index{
    NSTableCellView *cell=[table makeViewWithIdentifier:column.identifier owner:self];
    if(!cell){
        cell=[[NSTableCellView alloc] initWithFrame:NSMakeRect(0,0,column.width,table.rowHeight)];
        cell.identifier=column.identifier;
        NSTextField *text=[NSTextField labelWithString:@""];
        text.frame=NSMakeRect(9,6,column.width-14,20);
        text.autoresizingMask=NSViewWidthSizable;
        text.lineBreakMode=NSLineBreakByTruncatingMiddle;
        [cell addSubview:text];cell.textField=text;
    }
    NSTextField *label=cell.textField;
    label.stringValue=[self tableView:table objectValueForTableColumn:column row:index]?:@"";
    label.toolTip=label.stringValue;label.font=panelFont(largeType?15:14);
    label.textColor=[column.identifier isEqual:@"state"] && [self.rows[index][@"enabled"] boolValue] && ![self.rows[index][@"missing"] boolValue]?jade():plum();
    return cell;
}
-(NSInteger)numberOfRowsInTableView:(NSTableView *)t{return self.rows.count;}
-(id)tableView:(NSTableView *)t objectValueForTableColumn:(NSTableColumn *)col row:(NSInteger)i {
    NSDictionary *r=self.rows[i];
    if([col.identifier isEqual:@"state"])return tr([r[@"missing"] boolValue]?@"Missing":[r[@"enabled"] boolValue]?@"On":@"Off");
    if([col.identifier isEqual:@"group"])return tr(r[@"group"]);
    if([col.identifier isEqual:@"weight"])return [r[@"weight"] stringValue];
    return r[col.identifier];
}
-(id<NSPasteboardWriting>)tableView:(NSTableView *)t pasteboardWriterForRow:(NSInteger)row {
    NSPasteboardItem *item=[NSPasteboardItem new];
    [item setString:@(row).stringValue forType:motionType];return item;
}
-(NSDragOperation)tableView:(NSTableView *)t validateDrop:(id<NSDraggingInfo>)info proposedRow:(NSInteger)i proposedDropOperation:(NSTableViewDropOperation)op {
    if(info.draggingSource!=t)return NSDragOperationNone;
    [t setDropRow:i dropOperation:NSTableViewDropAbove];return NSDragOperationMove;
}
-(BOOL)tableView:(NSTableView *)t acceptDrop:(id<NSDraggingInfo>)info row:(NSInteger)i dropOperation:(NSTableViewDropOperation)op {
    if(info.draggingSource!=t)return NO;
    NSInteger src=[[info.draggingPasteboard stringForType:motionType] integerValue];
    self.next=i>src?i-1:i;
    queue([NSString stringWithFormat:@"arrange:%ld:%ld",(long)src,(long)i]);return YES;
}
-(void)tableViewSelectionDidChange:(NSNotification *)note {[self sync];}
-(void)sync {
    NSInteger i=self.table.selectedRow;
    BOOL ok=i>=0 && i<self.rows.count;
    self.layer.enabled=self.chain.enabled=self.loop.enabled=self.speed.enabled=self.fade.enabled=self.play.enabled=self.toggle.enabled=self.remove.enabled=ok;
    self.more.enabled=ok;
    BOOL dance=ok && [self.rows[i][@"group"] isEqual:@"Dance"];
    self.media.enabled=dance && ![menuStats[@"following"] boolValue];
    NSString *audio=ok && [self.rows[i][@"media"] isKindOfClass:NSString.class]?self.rows[i][@"media"]:nil;
    self.clearMedia.enabled=self.media.enabled && audio.length>0;
    self.mediaName.stringValue=audio.length?audio.lastPathComponent:tr(@"No audio");
    self.mediaName.toolTip=audio;
    if(!ok){self.caption.stringValue=@"";return;}
    NSDictionary *r=self.rows[i];
    self.caption.stringValue=[NSString stringWithFormat:@"%@   /   %@",tr(r[@"group"]),r[@"title"]];
    self.play.enabled=[r[@"enabled"] boolValue] && ![r[@"missing"] boolValue];
    self.toggle.title=tr([r[@"enabled"] boolValue]?@"Disable":@"Enable");
    fitControl(self.toggle,self.toggle.title);
    self.caption.toolTip=self.caption.stringValue;
    [self.speed selectItemWithTag:[r[@"speed"] integerValue]];
    [self.fade selectItemWithTag:[r[@"fade"] integerValue]];
    [self.layer selectItemAtIndex:[r[@"layer"] integerValue]];
    self.chain.state=[r[@"chain"] boolValue]?1:0;
    self.chain.enabled=[r[@"group"] isEqual:@"Idle"] || [r[@"group"] isEqual:@"Seat"];
    self.loop.enabled=!(self.chain.enabled && self.chain.state);
    self.loop.state=[r[@"loop"] boolValue]?NSControlStateValueOn:NSControlStateValueOff;
}
-(void)send:(NSControl *)sender {
    NSString *key=sender.identifier;
    NSInteger i=self.table.selectedRow;
    if([key isEqual:@"import"]) {
        NSMenuItem *item=[NSMenuItem new];
        item.representedObject=[@"vrma:" stringByAppendingString:@[@"Idle",@"Drag",@"Seat",@"Walk",@"Sleep",@"Dance"][self.group.indexOfSelectedItem]];
        self.next=self.rows.count;
        [drop choose:item];return;
    }
    if([key isEqual:@"endPreview"]){queue(key);return;}
    if(i<0 || i>=self.rows.count)return;
    self.next=i;
    if([key isEqual:@"mediaPicker"]){
        NSMenuItem *item=[NSMenuItem new];item.representedObject=[NSString stringWithFormat:@"media:%ld",(long)i];
        [drop choose:item];return;
    }
    if([key isEqual:@"clearMedia"]){queue([NSString stringWithFormat:@"media:%ld:",(long)i]);return;}
    if([key isEqual:@"tune"])queue([NSString stringWithFormat:@"tune:%ld:%ld:%ld:%d:%ld:%d",(long)i,(long)self.speed.selectedTag,(long)self.fade.selectedTag,self.loop.state==NSControlStateValueOn,(long)self.layer.indexOfSelectedItem,self.chain.state==NSControlStateValueOn]);
    else queue([NSString stringWithFormat:@"%@:%ld",key,(long)i]);
}
-(NSButton *)button:(NSString *)name key:(NSString *)key at:(CGFloat)x y:(CGFloat)y width:(CGFloat)w {
    NSButton *b=[StarButton buttonWithTitle:name target:self action:@selector(send:)];
    b.frame=NSMakeRect(x,y,w,30);b.identifier=key;[self.panel.contentView addSubview:b];return b;
}
-(NSPopUpButton *)options:(NSArray *)values at:(CGFloat)x y:(CGFloat)y suffix:(NSString *)suffix {
    NSPopUpButton *p=[[CharmChoice alloc] initWithFrame:NSMakeRect(x,y,122,30) pullsDown:NO];
    for(NSNumber *n in values){
        [p addItemWithTitle:[NSString stringWithFormat:@"%@%@",n,suffix]];
        p.lastItem.tag=n.integerValue;
    }
    p.target=self;p.action=@selector(send:);p.identifier=@"tune";
    [self.panel.contentView addSubview:p];return p;
}
-(instancetype)init {
    if(!(self=[super init]))return nil;
    _panel=[[PetalPanel alloc] initWithContentRect:NSMakeRect(0,0,534,472) styleMask:NSWindowStyleMaskTitled|NSWindowStyleMaskClosable backing:NSBackingStoreBuffered defer:NO];
    ((PetalBackdrop *)_panel.contentView).symbol=5;
    _panel.title=[@"MoeMate · " stringByAppendingString:tr(@"Motion library")];
    _panel.releasedWhenClosed=NO;_panel.hidesOnDeactivate=NO;_panel.level=NSFloatingWindowLevel;
    _group=[[CharmChoice alloc] initWithFrame:NSMakeRect(18,423,110,32) pullsDown:NO];
    [_group addItemsWithTitles:@[@"Idle",@"Drag",@"Seat",@"Walk",@"Sleep",@"Dance"]];
    [_panel.contentView addSubview:_group];
    [self button:@"Import VRMA…" key:@"import" at:136 y:424 width:130];
    NSButton *importButton=(id)_panel.contentView.subviews.lastObject;
    importButton.frame=NSMakeRect(324,423,192,32);
    _group.frame=NSMakeRect(129,423,185,32);
    NSTextField *groupLabel=[NSTextField labelWithString:@"Import to"];
    groupLabel.frame=NSMakeRect(22,426,104,23);[_panel.contentView addSubview:groupLabel];
    NSScrollView *scroll=[[NSScrollView alloc] initWithFrame:NSMakeRect(18,249,498,160)];
    scroll.hasVerticalScroller=YES;scroll.borderType=NSBezelBorder;
    _table=[NSTableView new];_table.focusRingType=NSFocusRingTypeNone;_table.rowHeight=32;_table.style=NSTableViewStylePlain;_table.intercellSpacing=NSMakeSize(2,2);_table.usesAlternatingRowBackgroundColors=NO;_table.backgroundColor=ivory();_table.gridStyleMask=NSTableViewSolidHorizontalGridLineMask;_table.gridColor=ink(0xe6dfce);
    for(NSArray *spec in @[@[@"group",@"Group",@84],@[@"title",@"Motion",@235],@[@"weight",@"Weight",@61],@[@"state",@"Status",@78]]) {
        NSTableColumn *col=[[NSTableColumn alloc] initWithIdentifier:spec[0]];
        col.headerCell=[[MotionHeader alloc] initTextCell:tr(spec[1])];col.width=[spec[2] doubleValue];col.editable=NO;[_table addTableColumn:col];
    }
    [_table tableColumnWithIdentifier:@"weight"].hidden=YES;
    [_table tableColumnWithIdentifier:@"title"].width=294;
    _table.toolTip=tr(@"Drag rows to reorder within each group");
    _table.delegate=self;_table.dataSource=self;[_table registerForDraggedTypes:@[motionType]];
    [_table setDraggingSourceOperationMask:NSDragOperationMove forLocal:YES];
    scroll.documentView=_table;[_panel.contentView addSubview:scroll];
    _media=[self button:@"Choose audio…" key:@"mediaPicker" at:24 y:213 width:156];
    _clearMedia=[self button:@"Clear" key:@"clearMedia" at:436 y:213 width:74];
    _mediaName=[NSTextField labelWithString:tr(@"No audio")];
    _mediaName.frame=NSMakeRect(189,216,239,23);_mediaName.lineBreakMode=NSLineBreakByTruncatingMiddle;
    [_panel.contentView addSubview:_mediaName];
    _caption=[NSTextField labelWithString:@""];_caption.font=[NSFont boldSystemFontOfSize:14];
    NSView *box=[[NSView alloc] initWithFrame:NSMakeRect(18,61,498,97)];
    box.wantsLayer=YES;box.layer.cornerRadius=12;box.layer.backgroundColor=ivory().CGColor;
    [_panel.contentView addSubview:box];
    _caption.lineBreakMode=NSLineBreakByTruncatingMiddle;
    _caption.frame=NSMakeRect(24,171,267,24);[_panel.contentView addSubview:_caption];
    _speed=[self options:@[@25,@50,@75,@100,@125,@150,@175,@200] at:26 y:72 suffix:@"%"];
    _fade=[self options:@[@0,@100,@250,@500,@750,@1000,@1500,@2000,@3000] at:153 y:72 suffix:@" ms"];
    _loop=[CharmToggle checkboxWithTitle:@"Loop" target:self action:@selector(send:)];
    _loop.frame=NSMakeRect(285,72,90,30);_loop.identifier=@"tune";[_panel.contentView addSubview:_loop];
    _layer=[[CharmChoice alloc] initWithFrame:NSMakeRect(293,113,212,30) pullsDown:NO];
    [_layer addItemsWithTitles:@[@"Full body",@"Upper body",@"Lower body",@"Face only"]];
    _layer.target=self;_layer.action=@selector(send:);_layer.identifier=@"tune";
    [_panel.contentView addSubview:_layer];
    _chain=[CharmToggle checkboxWithTitle:@"Play next" target:self action:@selector(send:)];
    _chain.frame=NSMakeRect(383,72,122,30);_chain.identifier=@"tune";
    [_panel.contentView addSubview:_chain];
    _play=[self button:@"Preview once" key:@"preview" at:14 y:20 width:128];
    [self button:@"Stop" key:@"endPreview" at:144 y:20 width:80];
    _toggle=[self button:@"Disable" key:@"toggleMotion" at:307 y:20 width:100];
    _remove=[self button:@"Remove" key:@"removeMotion" at:410 y:20 width:110];
    NSTextField *speedLabel=[NSTextField labelWithString:@"Playback speed"];
    NSTextField *fadeLabel=[NSTextField labelWithString:@"Transition"];
    speedLabel.frame=NSMakeRect(32,115,116,23);fadeLabel.frame=NSMakeRect(159,115,116,23);
    [_panel.contentView addSubview:speedLabel];[_panel.contentView addSubview:fadeLabel];
    _speed.accessibilityLabel=tr(@"Playback speed");_fade.accessibilityLabel=tr(@"Transition");
    decorate(_panel);
    _more=[StarDisclosure buttonWithTitle:@"" target:nil action:NULL];
    _more.frame=NSMakeRect(295,168,216,32);
    [_more foldPanel:_panel title:@"Advanced" height:106
        details:@[box,speedLabel,fadeLabel,_speed,_fade,_loop,_chain,_layer]
        above:@[groupLabel,_group,importButton,scroll,_caption,_media,_clearMedia,_mediaName]];
    return self;
}
@end
static MotionPanel *studio;
void MMStudio(const char *json,int refresh) {
    mainCall(^{
        if(!json){[studio.panel close];studio=nil;return;}
        if(refresh && !studio.panel.visible)return;
        if(!studio)studio=[MotionPanel new];
        studio.rows=[NSJSONSerialization JSONObjectWithData:[NSData dataWithBytes:json length:strlen(json)] options:0 error:nil];
        [studio.table reloadData];
        if(studio.rows.count){
            NSInteger i=MIN(MAX(0,studio.next),(NSInteger)studio.rows.count-1);
            [studio.table selectRowIndexes:[NSIndexSet indexSetWithIndex:i] byExtendingSelection:NO];
            [studio.table scrollRowToVisible:i];
        }
        [studio sync];
        if([NSProcessInfo.processInfo.arguments containsObject:@"-desktopTrace"] && [NSProcessInfo.processInfo.arguments containsObject:@"-mediaFolder"])
            NSLog(@"MediaPanel %ld",(long)studio.panel.windowNumber);
        if(!refresh){preparePanel(studio.panel,@"studio");[NSApp activateIgnoringOtherApps:YES];[studio.panel makeKeyAndOrderFront:nil];}
    });
}
