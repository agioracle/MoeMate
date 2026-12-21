static NSPanel *noticeWindow;
static NSButton *noticeText;
static BOOL persistentNotice;
static NSString *clockTime(NSInteger seconds,BOOL timer){
    seconds=MAX(0,seconds);
    return timer?[NSString stringWithFormat:@"%02ld:%02ld:%02ld",(long)seconds/3600,(long)seconds/60%60,(long)seconds%60]:
        [NSString stringWithFormat:@"%02ld:%02ld",(long)seconds/60,(long)seconds%60];
}
static void clockAction(NSString *op,NSDictionary *task){
    NSData *data=[NSJSONSerialization dataWithJSONObject:@{@"op":op,@"task":task?:@{}} options:0 error:nil];
    if(data)queue([@"clock:" stringByAppendingString:[[NSString alloc] initWithData:data encoding:NSUTF8StringEncoding]]);
}
static NSTextField *clockLabel(NSView *parent,NSString *title,NSRect frame,CGFloat size){
    NSTextField *l=[NSTextField labelWithString:title];l.frame=frame;
    l.font=panelFont(size+(largeType?1:0));l.textColor=plum();l.lineBreakMode=NSLineBreakByTruncatingTail;
    l.toolTip=title;[parent addSubview:l];return l;
}
static NSView *clockCard(NSView *parent,NSRect box){
    NSView *v=[[NSView alloc] initWithFrame:box];v.wantsLayer=YES;v.layer.cornerRadius=14;
    v.layer.backgroundColor=[ivory() colorWithAlphaComponent:.8].CGColor;
    v.layer.borderWidth=1;v.layer.borderColor=[rim() colorWithAlphaComponent:.65].CGColor;
    [parent addSubview:v];return v;
}
static NSArray *weekNames(void){
    return @[tr(@"Mo"),tr(@"Tu"),tr(@"We"),tr(@"Th"),tr(@"Fr"),tr(@"Sa"),tr(@"Su")];
}
static NSString *weekTitle(NSInteger mask){
    if(!mask || mask==127)return tr(@"Daily");
    NSMutableArray *names=[NSMutableArray new];
    for(int i=0;i<7;i++)if(mask&(1<<i))[names addObject:weekNames()[i]];
    return [names componentsJoinedByString:@" "];
}
@interface MMClockPage : NSObject<NSWindowDelegate,NSTextFieldDelegate>
@property(nonatomic,strong) PetalPanel *window;
@property(nonatomic,strong) NSView *list,*editor;
@property(nonatomic,strong) NSScrollView *scroll;
@property(nonatomic,strong) NSTextField *entry,*volumeText,*heading,*fileName,*repeatLabel;
@property(nonatomic,strong) CharmChoice *hour,*minute,*second,*duration;
@property(nonatomic,strong) CharmSlider *volume;
@property(nonatomic,strong) NSSegmentedControl *days,*sound;
@property(nonatomic,strong) NSButton *add,*timerLink,*quickStart,*save,*remove,*choose,*preview,*bubbles,*chinese;
@property(nonatomic,strong) NSArray *rows;
@property(nonatomic,strong) NSMutableArray *clocks;
@property(nonatomic,copy) NSString *soundPath,*editing;
@property(nonatomic,copy) dispatch_block_t previous;
@property(nonatomic) BOOL timerMode;
-(instancetype)initTimer:(BOOL)timer;
-(void)sync:(NSDictionary *)data;
-(void)tick;
@end
@implementation MMClockPage
-(NSButton *)button:(NSString *)title key:(NSString *)key in:(NSView *)view frame:(NSRect)frame {
    NSButton *b=[StarButton buttonWithTitle:tr(title) target:self action:@selector(send:)];
    b.identifier=key;b.frame=frame;petalControl(b);fitControl(b,b.title);[view addSubview:b];return b;
}
-(instancetype)initTimer:(BOOL)timer {
    if(!(self=[super init]))return nil;
    _timerMode=timer;
    _window=[[PetalPanel alloc] initWithContentRect:NSMakeRect(0,0,482,546)
        styleMask:NSWindowStyleMaskTitled|NSWindowStyleMaskClosable backing:NSBackingStoreBuffered defer:NO];
    _window.title=tr(timer?@"Countdown":@"Alarm");_window.releasedWhenClosed=NO;
    _window.hidesOnDeactivate=NO;_window.level=NSFloatingWindowLevel;_window.delegate=self;
    ((PetalBackdrop *)_window.contentView).symbol=9;
    _list=[[NSView alloc] initWithFrame:NSMakeRect(22,20,438,510)];
    _editor=[[NSView alloc] initWithFrame:_list.frame];_editor.hidden=YES;
    [_window.contentView addSubview:_list];[_window.contentView addSubview:_editor];
    _heading=clockLabel(_list,@"",NSMakeRect(4,467,234,34),19);_heading.textColor=accent();
    _add=[self button:timer?@"Add timer":@"Add new alarm" key:@"add" in:_list frame:NSMakeRect(245,464,190,39)];
    panelButtonType(_add,largeType?16:14,.6);
    _scroll=[[NSScrollView alloc] initWithFrame:NSMakeRect(0,111,438,338)];
    _scroll.hasVerticalScroller=YES;_scroll.autohidesScrollers=YES;_scroll.scrollerStyle=NSScrollerStyleOverlay;
    _scroll.borderType=NSNoBorder;_scroll.drawsBackground=NO;[_list addSubview:_scroll];
    if(timer){
        NSView *base=clockCard(_list,NSMakeRect(0,0,438,98));
        clockLabel(base,tr(@"Quick timer"),NSMakeRect(16,58,398,24),15);
        _duration=[[CharmChoice alloc] initWithFrame:NSMakeRect(16,14,220,38) pullsDown:NO];
        for(NSNumber *n in @[@10,@60,@300,@600,@900,@1500,@1800,@2700,@3600]){
            [_duration addItemWithTitle:clockTime(n.integerValue,YES)];_duration.lastItem.tag=n.integerValue;
        }
        [_duration selectItemWithTag:300];[base addSubview:_duration];
        _quickStart=[self button:@"Start" key:@"start" in:base frame:NSMakeRect(246,14,174,38)];
        _clocks=[NSMutableArray new];
    }else{
        for(int i=0;i<2;i++){
            NSButton *b=[CharmToggle checkboxWithTitle:i?@"中文气泡":tr(@"Occasional messages") target:self action:@selector(send:)];
            b.identifier=i?@"chinese":@"bubbles";b.frame=NSMakeRect(6,52-i*43,234,33);
            [_list addSubview:b];if(i)_chinese=b;else _bubbles=b;
        }
        [self button:@"Countdown" key:@"countdown" in:_list frame:NSMakeRect(246,47,186,40)];
    }
    NSView *time=clockCard(_editor,NSMakeRect(0,342,438,162));
    for(int i=0;i<(timer?3:2);i++){
        CGFloat x=timer?20+136*i:20+204*i,w=timer?124:194;
        NSString *name=tr(@[@"Hour",@"Minute",@"Second"][i]);
        clockLabel(time,name,NSMakeRect(x,124,w,24),14);
        CharmChoice *c=[[CharmChoice alloc] initWithFrame:NSMakeRect(x,79,w,40) pullsDown:NO];
        for(int n=0;n<(i?60:24);n++)[c addItemWithTitle:[NSString stringWithFormat:@"%02d",n]];
        if(timer){c.target=self;c.action=@selector(validateEntry:);}
        c.accessibilityLabel=name;[time addSubview:c];
        if(!i)_hour=c;else if(i==1)_minute=c;else _second=c;
    }
    if(!timer){
        _days=[CharmTabs segmentedControlWithLabels:weekNames() trackingMode:NSSegmentSwitchTrackingSelectAny target:self action:@selector(week:)];
        _days.frame=NSMakeRect(17,10,404,36);[time addSubview:_days];
        _repeatLabel=clockLabel(time,@"",NSMakeRect(20,49,236,23),13);
        _timerLink=[self button:@"Countdown" key:@"countdown" in:time frame:NSMakeRect(271,48,146,28)];
    }else{
        NSArray *durations=@[@60,@300,@900,@1500,@3600];
        for(int i=0;i<5;i++){
            NSButton *b=[self button:[NSString stringWithFormat:@"%d′",[durations[i] intValue]/60] key:@"preset" in:time frame:NSMakeRect(19+i*81,20,75,34)];
            b.tag=[durations[i] integerValue];
        }
    }
    clockLabel(_editor,tr(@"Reminder text"),NSMakeRect(4,304,420,25),16);
    StarField *field=[[StarField alloc] initWithFrame:NSMakeRect(4,258,430,40)];
    _entry=[NSTextField textFieldWithString:@""];_entry.frame=NSMakeRect(12,8,406,23);
    _entry.usesSingleLineMode=YES;_entry.delegate=self;_entry.placeholderString=tr(timer?@"Timer finished":@"Reminder");
    _entry.accessibilityLabel=tr(@"Reminder text");_entry.bezeled=NO;_entry.bordered=NO;_entry.drawsBackground=NO;
    _entry.font=panelFont(largeType?17:15);_entry.textColor=plum();
    [field addSubview:_entry];[field bind:_entry dark:NO];[_editor addSubview:field];
    NSView *audio=clockCard(_editor,NSMakeRect(0,65,438,175));
    _sound=[CharmTabs segmentedControlWithLabels:@[tr(@"Silent"),tr(@"Knock"),@"WAV"] trackingMode:NSSegmentSwitchTrackingSelectOne target:self action:@selector(soundChanged:)];
    _sound.frame=NSMakeRect(15,117,405,42);_sound.accessibilityLabel=tr(@"Audio");[audio addSubview:_sound];
    _fileName=clockLabel(audio,@"",NSMakeRect(18,72,263,26),14);
    _choose=[self button:@"Choose WAV…" key:@"choose" in:audio frame:NSMakeRect(272,69,148,36)];
    _volume=[CharmSlider sliderWithValue:55 minValue:0 maxValue:100 target:self action:@selector(slide:)];
    _volume.frame=NSMakeRect(16,17,204,31);_volume.accessibilityLabel=tr(@"Audio");[audio addSubview:_volume];
    _volumeText=clockLabel(audio,@"",NSMakeRect(225,19,62,23),14);
    _preview=[self button:@"Listen" key:@"preview" in:audio frame:NSMakeRect(286,14,134,37)];
    _remove=[self button:@"Remove" key:@"remove" in:_editor frame:NSMakeRect(3,5,124,42)];
    [self button:@"Cancel" key:@"cancel" in:_editor frame:NSMakeRect(148,5,130,42)];
    _save=[self button:@"Save" key:@"save" in:_editor frame:NSMakeRect(288,5,146,42)];
    return self;
}
-(void)slide:(id)sender{
    _volumeText.stringValue=[NSString stringWithFormat:@"%ld%%",(long)_volume.integerValue];
}
-(void)soundChanged:(id)sender{
    BOOL silent=_sound.selectedSegment==0,wav=_sound.selectedSegment==2;
    _choose.hidden=!wav;_volume.enabled=!silent;
    _preview.enabled=!silent && (!wav || _soundPath.length);
    [self validateEntry:nil];
    _fileName.stringValue=wav?(_soundPath.length?_soundPath.lastPathComponent:tr(@"Choose WAV…")):tr(silent?@"Silent":@"Knock");
    _fileName.toolTip=_fileName.stringValue;
    [self slide:nil];
    if(sender)clockAction(@"quiet",nil);
}
-(void)controlTextDidChange:(NSNotification *)notification{[self validateEntry:nil];}
-(void)validateEntry:(id)sender{
    BOOL valid=_entry.stringValue.length<=120;
    _entry.textColor=valid?plum():ink(0xac4243);
    BOOL durationOK=!_timerMode || _hour.indexOfSelectedItem || _minute.indexOfSelectedItem || _second.indexOfSelectedItem;
    _save.enabled=valid && durationOK && (_sound.selectedSegment!=2 || _soundPath.length);
    _save.title=valid?tr(!_editing.length && _timerMode?@"Start":@"Save"):[NSString stringWithFormat:@"%ld / 120",(long)_entry.stringValue.length];
}
-(NSInteger)mask {
    NSInteger mask=0;
    for(int i=0;i<7;i++)if([_days isSelectedForSegment:i])mask|=1<<i;
    return mask?:127;
}
-(void)week:(id)sender{_repeatLabel.stringValue=weekTitle([self mask]);}
-(void)time:(NSInteger)seconds {
    [_hour selectItemAtIndex:seconds/3600%24];[_minute selectItemAtIndex:seconds/60%60];[_second selectItemAtIndex:seconds%60];
}
-(void)finish {
    if(_editor.hidden)return;
    [_window makeFirstResponder:nil];
    _editor.hidden=YES;_list.hidden=NO;_editing=nil;
    _window.title=tr(_timerMode?@"Countdown":@"Alarm");
    _window.returnAction=_previous;_previous=nil;starArrive(_list);
    clockAction(@"quiet",nil);
}
-(void)windowWillClose:(NSNotification *)notification{
    _previous=nil;[self finish];
}
-(void)edit:(NSDictionary *)row {
    _editing=row[@"id"]?:@"";
    _window.title=row?[NSString stringWithFormat:@"%@ · %@",tr(@"Edit"),tr(_timerMode?@"Countdown":@"Alarm")]:tr(_timerMode?@"Add timer":@"Add new alarm");
    _previous=_window.returnAction;
    __weak MMClockPage *weak=self;
    dispatch_block_t prior=_previous;
    _window.returnAction=^{[weak finish];weak.window.returnAction=prior;[weak.window makeKeyAndOrderFront:nil];};
    _list.hidden=YES;_editor.hidden=NO;_remove.hidden=!row;
    [self time:_timerMode?(row?[row[@"seconds"] integerValue]:300):(row?[row[@"minute"] integerValue]:420)*60];
    if(!_timerMode){
        NSInteger mask=row?[row[@"days"] integerValue]:127;
        for(int i=0;i<7;i++)[_days setSelected:(mask&(1<<i))!=0 forSegment:i];
        [self week:nil];
    }
    _entry.stringValue=row[@"text"]?:@"";_entry.textColor=plum();
    NSString *sound=row[@"sound"]?:@"tap";
    _soundPath=[sound isEqual:@"tap"]?@"":sound;
    _sound.selectedSegment=!sound.length?0:_soundPath.length?2:1;
    _volume.integerValue=row?[row[@"volume"] integerValue]:55;
    [self soundChanged:nil];_save.title=tr(!row && _timerMode?@"Start":@"Save");
    fitControl(_save,_save.title);starArrive(_editor);
}
-(void)send:(NSControl *)item {
    NSString *name=item.identifier;
    if([name isEqual:@"ack"]){clockAction(@"ack",@{@"id":_rows[item.tag][@"id"]});return;}
    if([name isEqual:@"add"]){[self edit:nil];return;}
    if([name isEqual:@"cancel"]){[self finish];return;}
    if([name isEqual:@"preset"]){[self time:item.tag];[self validateEntry:nil];return;}
    if([name isEqual:@"start"]){queue([NSString stringWithFormat:@"timer:%ld",(long)_duration.selectedTag]);return;}
    if([name isEqual:@"choose"]){
        NSOpenPanel *picker=NSOpenPanel.openPanel;
        picker.allowedContentTypes=@[UTTypeWAV];picker.level=_window.level+1;
        NSArray *args=NSProcessInfo.processInfo.arguments;
        NSUInteger index=[args indexOfObject:@"-clockWav"];
        BOOL fixture=index!=NSNotFound && index+1<args.count && [args containsObject:@"-desktopTrace"] && [args containsObject:@"-clockPicker"];
        if(fixture)picker.directoryURL=[NSURL fileURLWithPath:[args[index+1] stringByDeletingLastPathComponent] isDirectory:YES];
        modal=YES;
        [picker beginWithCompletionHandler:^(NSModalResponse result){
            modal=NO;
            if(result==NSModalResponseOK){
                self.soundPath=picker.URL.path;[self soundChanged:nil];
                if(fixture)NSLog(@"ClockPicked %@",picker.URL.lastPathComponent);
            }
            [self.window makeKeyAndOrderFront:nil];
        }];
        if(fixture)NSLog(@"ClockPicker %ld",(long)picker.windowNumber);
        return;
    }
    if([name isEqual:@"save"] || [name isEqual:@"preview"]){
        [_window makeFirstResponder:nil];
        NSInteger minutes=_hour.indexOfSelectedItem*60+_minute.indexOfSelectedItem;
        NSInteger seconds=_timerMode?minutes*60+_second.indexOfSelectedItem:0;
        if([name isEqual:@"save"] && (!_save.enabled || (_timerMode && !seconds)))return;
        NSString *sound=_sound.selectedSegment==0?@"":_sound.selectedSegment==1?@"tap":_soundPath;
        clockAction(name,@{@"id":_editing,@"text":_entry.stringValue,@"timer":@(_timerMode),@"minute":@(minutes),
            @"seconds":@(seconds),@"days":@(_timerMode?127:[self mask]),@"sound":sound,@"volume":@(_volume.integerValue)});
        if([name isEqual:@"save"])[self finish];return;
    }
    if([name isEqual:@"remove"]){clockAction(name,@{@"id":_editing});[self finish];return;}
    if([name isEqual:@"countdown"]){clockAction(@"quiet",nil);queueChild(_window,name);return;}
    if([name isEqual:@"bubbles"] || [name isEqual:@"chinese"]){queue(name);return;}
    if(item.tag<0 || item.tag>=_rows.count)return;
    NSDictionary *row=_rows[item.tag];
    if([name isEqual:@"edit"])[self edit:row];
    else clockAction(name,@{@"id":row[@"id"]});
}
-(void)tick{
    if(!_timerMode || !_window.visible || !_editor.hidden)return;
    NSInteger now=(NSInteger)NSDate.date.timeIntervalSince1970;
    for(NSTextField *label in _clocks){
        NSInteger end=[_rows[label.tag][@"deadline"] integerValue];
        if(end>0)label.stringValue=clockTime(end-now,YES);
    }
}
-(void)sync:(NSDictionary *)data {
    NSMutableArray *filtered=[NSMutableArray new];
    for(NSDictionary *e in data[@"items"])if([e[@"timer"] boolValue]==_timerMode)[filtered addObject:e];
    _rows=filtered;[_clocks removeAllObjects];
    _bubbles.state=[data[@"bubbles"] boolValue];_chinese.state=[data[@"chinese"] boolValue];
    _chinese.hidden=!_bubbles.state;
    NSInteger enabledCount=0;
    for(NSDictionary *task in _rows)if(_timerMode?[task[@"deadline"] longLongValue]>0:[task[@"enabled"] boolValue])enabledCount++;
    _heading.stringValue=[NSString stringWithFormat:@"✦  %@   %ld / %ld",tr(_timerMode?@"Running":@"Enabled"),(long)enabledCount,(long)_rows.count];
    CGFloat h=MAX(NSHeight(_scroll.bounds),_rows.count*84+6);
    NSView *body=[[NSView alloc] initWithFrame:NSMakeRect(0,0,426,h)];
    if(!_rows.count){
        NSImageView *icon=[[NSImageView alloc] initWithFrame:NSMakeRect(173,175,80,80)];
        icon.image=[NSImage imageWithSystemSymbolName:_timerMode?@"timer":@"alarm" accessibilityDescription:nil];
        icon.imageScaling=NSImageScaleProportionallyUpOrDown;icon.contentTintColor=accent();[body addSubview:icon];
        NSTextField *empty=clockLabel(body,tr(_timerMode?@"No timers yet":@"No alarms yet"),NSMakeRect(10,115,406,38),18);
        empty.alignment=NSTextAlignmentCenter;
    }
    for(NSInteger i=0;i<_rows.count;i++){
        NSDictionary *e=_rows[i];
        BOOL running=[e[@"deadline"] longLongValue]>0,paused=[e[@"remaining"] integerValue]>0;
        BOOL active=[e[@"id"] isEqual:data[@"active"]] || [data[@"pending"] containsObject:e[@"id"]];
        BOOL enabled=_timerMode?running:[e[@"enabled"] boolValue];
        NSView *card=clockCard(body,NSMakeRect(1,h-82-84*i,424,76));
        if(active)card.layer.backgroundColor=ink(0xffe7ae).CGColor;
        NSString *title=[e[@"text"] length]?e[@"text"]:tr(_timerMode?@"Countdown":@"Alarm");
        BOOL audible=[e[@"sound"] length] && [e[@"volume"] intValue]>0;
        NSTextField *label=clockLabel(card,title,NSMakeRect(15,42,216,24),16);
        label.textColor=enabled || active?plum():accent();
        NSString *time=clockTime([e[_timerMode?(paused?@"remaining":@"seconds"):@"minute"] integerValue],_timerMode);
        NSTextField *stamp=clockLabel(card,time,NSMakeRect(15,9,_timerMode?115:68,28),18);
        stamp.font=[NSFont monospacedDigitSystemFontOfSize:19 weight:NSFontWeightSemibold];stamp.textColor=accent();stamp.tag=i;
        if(_timerMode)[_clocks addObject:stamp];
        NSString *details=_timerMode?tr(running?@"Running":paused?@"Paused":@"Ready"):weekTitle([e[@"days"] integerValue]);
        clockLabel(card,details,NSMakeRect(_timerMode?125:85,12,_timerMode?95:141,22),13);
        NSImageView *speaker=[[NSImageView alloc] initWithFrame:NSMakeRect(228,43,18,20)];
        speaker.image=[NSImage imageWithSystemSymbolName:audible?@"speaker.wave.2":@"speaker.slash" accessibilityDescription:tr(@"Audio")];
        speaker.contentTintColor=accent();[card addSubview:speaker];
        NSString *key=active?@"ack":@"toggle";
        NSString *verb=active?@"Dismiss":_timerMode?(running?@"Pause":paused?@"Resume":@"Start"):(enabled?@"Disable":@"Enable");
        NSButton *toggle=[self button:verb key:key in:card frame:NSMakeRect(255,39,92,31)];
        toggle.tag=i;toggle.accessibilityLabel=[NSString stringWithFormat:@"%@ · %@",toggle.title,title];
        NSButton *edit=[self button:@"Edit" key:@"edit" in:card frame:NSMakeRect(352,39,63,31)];edit.tag=i;
        if(_timerMode && !active && (running || paused)){
            [self button:@"Restart" key:@"restart" in:card frame:NSMakeRect(255,6,92,29)].tag=i;
            [self button:@"Stop" key:@"stop" in:card frame:NSMakeRect(352,6,63,29)].tag=i;
        }else{
            NSTextField *state=clockLabel(card,active?tr(@"Due"):tr(enabled?@"On":@"Off"),NSMakeRect(250,9,155,23),13);
            state.alignment=NSTextAlignmentRight;state.textColor=accent();
        }
    }
    CGFloat oldTop=NSHeight(_scroll.documentView.frame)-NSMaxY(_scroll.contentView.bounds);
    _scroll.documentView=body;
    [body scrollPoint:NSMakePoint(0,MAX(0,h-NSHeight(_scroll.bounds)-MAX(0,oldTop)))];
    [self tick];
}
@end
@interface ReminderPanel : NSObject
@property(nonatomic,strong) MMClockPage *alarms,*timers;
@property(nonatomic,readonly) PetalPanel *panel,*timer;
@property(nonatomic,strong) NSTimer *ticker;
@end
@implementation ReminderPanel
-(PetalPanel *)panel{return _alarms.window;}
-(PetalPanel *)timer{return _timers.window;}
-(instancetype)init{
    if(!(self=[super init]))return nil;
    _alarms=[[MMClockPage alloc] initTimer:NO];_timers=[[MMClockPage alloc] initTimer:YES];return self;
}
-(void)send:(NSButton *)sender{queue(@"dismiss");}
-(void)dealloc{[_ticker invalidate];}
@end
static ReminderPanel *reminders;
void MMReminders(const char *json,int open){
    mainCall(^{
        if(!open && !reminders.panel.visible && !reminders.timer.visible)return;
        if(!reminders)reminders=[ReminderPanel new];
        NSDictionary *data=[NSJSONSerialization JSONObjectWithData:[NSData dataWithBytes:json length:strlen(json)] options:0 error:nil];
        if(open){
            PetalPanel *target=open==2?reminders.timer:reminders.panel;
            preparePanel(target,open==2?@"countdown":@"reminders");
            [(open==2?reminders.panel:reminders.timer) orderOut:nil];
            [NSApp activateIgnoringOtherApps:YES];[target makeKeyAndOrderFront:nil];
            if(!reminders.ticker.valid)reminders.ticker=[NSTimer scheduledTimerWithTimeInterval:.5 repeats:YES block:^(NSTimer *timer){
                if(!reminders.timer.visible && !reminders.panel.visible){[timer invalidate];return;}
                [reminders.timers tick];
            }];
        }
        [reminders.alarms sync:data];[reminders.timers sync:data];
    });
}
@interface ClockAlert : NSButton
@property(nonatomic,copy) NSString *message;
@end
@implementation ClockAlert
-(void)drawRect:(NSRect)dirty{
    NSRect box=NSInsetRect(self.bounds,1,1);
    pill(box,17,self.highlighted?ink(0xffedc9):ivory());starLine(box,17,gold());
    starLine(NSInsetRect(box,4,4),13,rim());
    NSMutableParagraphStyle *style=[NSMutableParagraphStyle new];
    style.alignment=NSTextAlignmentCenter;style.lineBreakMode=NSLineBreakByCharWrapping;
    NSDictionary *attributes=@{NSFontAttributeName:roundFont(largeType?18:16,NSFontWeightSemibold),
        NSForegroundColorAttributeName:plum(),NSParagraphStyleAttributeName:style};
    [_message drawWithRect:NSMakeRect(15,16,278,NSHeight(box)-47) options:NSStringDrawingUsesLineFragmentOrigin|NSStringDrawingUsesFontLeading attributes:attributes];
    caption([NSString stringWithFormat:@"✦   %@   ✦",tr(@"Dismiss")],NSMakeRect(10,NSHeight(self.bounds)-33,288,21),13,accent(),NSTextAlignmentCenter);
}
@end
static void positionNotice(void) {
    if(!noticeWindow || !pet)return;
    noticeWindow.level=pet.level+1;
    if(hidden || suppressed){[noticeWindow orderOut:nil];return;}
    NSRect area=(pet.screen?:NSScreen.mainScreen).visibleFrame,r=pet.frame;
    CGFloat w=NSWidth(noticeWindow.frame),h=NSHeight(noticeWindow.frame);
    CGFloat y=NSMaxY(r)+4;
    if(y+h>NSMaxY(area))y=NSMinY(r)-h-4;
    [noticeWindow setFrameOrigin:NSMakePoint(limit(NSMidX(r)-w/2,NSMinX(area),NSMaxX(area)-w),limit(y,NSMinY(area),NSMaxY(area)-h))];
    if(!noticeWindow.visible)[noticeWindow orderFrontRegardless];
}
static NSTimer *lineReveal;
void MMNotice(const char *text,int alert) {
    mainCall(^{
        [lineReveal invalidate];lineReveal=nil;
        if(!text || persistentNotice!=(alert!=0)){
            [noticeWindow orderOut:nil];noticeWindow=nil;noticeText=nil;persistentNotice=NO;
            if(!text)return;
        }
        if(!reminders)reminders=[ReminderPanel new];
        NSString *line=[NSString stringWithUTF8String:text];
        if(!noticeWindow){
            noticeWindow=[[NSPanel alloc] initWithContentRect:NSMakeRect(0,0,268,44)
                styleMask:NSWindowStyleMaskBorderless|NSWindowStyleMaskNonactivatingPanel backing:NSBackingStoreBuffered defer:NO];
            noticeWindow.backgroundColor=NSColor.clearColor;noticeWindow.opaque=NO;
            Class type=alert?ClockAlert.class:NSButton.class;
            noticeText=[type buttonWithTitle:@"" target:reminders action:@selector(send:)];
            noticeText.identifier=@"dismiss";noticeText.frame=noticeWindow.contentView.bounds;
            noticeText.bordered=NO;noticeText.wantsLayer=YES;noticeText.layer.cornerRadius=17;
            [noticeWindow.contentView addSubview:noticeText];
        }
        persistentNotice=alert!=0;
        noticeWindow.ignoresMouseEvents=!persistentNotice;
        if(alert){
            NSMutableParagraphStyle *style=[NSMutableParagraphStyle new];style.lineBreakMode=NSLineBreakByCharWrapping;
            NSRect needed=[line boundingRectWithSize:NSMakeSize(278,400) options:NSStringDrawingUsesLineFragmentOrigin|NSStringDrawingUsesFontLeading
                attributes:@{NSFontAttributeName:roundFont(largeType?18:16,NSFontWeightSemibold),NSParagraphStyleAttributeName:style}];
            [noticeWindow setContentSize:NSMakeSize(308,MAX(82,ceil(NSHeight(needed))+58))];
            noticeText.frame=noticeWindow.contentView.bounds;
            [(ClockAlert *)noticeText setMessage:line];noticeText.accessibilityLabel=[line stringByAppendingFormat:@" · %@",tr(@"Dismiss")];
            noticeText.needsDisplay=YES;starArrive(noticeText);
        }else{
            noticeText.layer.backgroundColor=ivory().CGColor;
            noticeText.layer.borderColor=NSColor.whiteColor.CGColor;noticeText.layer.borderWidth=2;
            CGFloat pt=largeType?17:14;
            while(pt>10 && [line sizeWithAttributes:@{NSFontAttributeName:[NSFont systemFontOfSize:pt weight:NSFontWeightMedium]}].width>254)pt--;
            noticeText.attributedTitle=[[NSAttributedString alloc] initWithString:line
                attributes:@{NSForegroundColorAttributeName:plum(),NSFontAttributeName:[NSFont systemFontOfSize:pt weight:NSFontWeightMedium]}];
        }
        positionNotice();
    });
}
void MMMessage(const char *text,int speed){
    MMNotice(text,0);
    mainCall(^{
        NSString *line=[NSString stringWithUTF8String:text];
        NSMutableParagraphStyle *style=[NSMutableParagraphStyle new];style.lineBreakMode=NSLineBreakByWordWrapping;style.alignment=NSTextAlignmentCenter;
        NSDictionary *attributes=@{NSParagraphStyleAttributeName:style,NSFontAttributeName:roundFont(largeType?17:15,NSFontWeightMedium),NSForegroundColorAttributeName:plum()};
        CGFloat single=ceil([line sizeWithAttributes:attributes].width);
        CGFloat width=MIN(368,MAX(308,single+40));
        NSRect box=[line boundingRectWithSize:NSMakeSize(width-38,450) options:NSStringDrawingUsesLineFragmentOrigin|NSStringDrawingUsesFontLeading attributes:attributes];
        [noticeWindow setContentSize:NSMakeSize(width,MAX(50,ceil(NSHeight(box))+32))];
        noticeText.frame=NSInsetRect(noticeWindow.contentView.bounds,10,4);noticeText.cell.wraps=YES;noticeText.cell.lineBreakMode=NSLineBreakByWordWrapping;
        noticeWindow.contentView.wantsLayer=YES;noticeWindow.contentView.layer.backgroundColor=ivory().CGColor;noticeWindow.contentView.layer.cornerRadius=17;
        noticeText.layer.borderWidth=0;noticeText.accessibilityLabel=line;positionNotice();
        __block NSUInteger index=0;
        void (^draw)(void)=^{
            NSMutableAttributedString *label=[[NSMutableAttributedString alloc] initWithString:line attributes:attributes];
            if(index<line.length)[label addAttribute:NSForegroundColorAttributeName value:NSColor.clearColor range:NSMakeRange(index,line.length-index)];
            noticeText.attributedTitle=label;
        };
        if(!canAnimate()){index=line.length;draw();return;}
        draw();
        lineReveal=[NSTimer scheduledTimerWithTimeInterval:1./MAX(5,speed) repeats:YES block:^(NSTimer *timer){
            if(index<line.length)index=NSMaxRange([line rangeOfComposedCharacterSequenceAtIndex:index]);
            draw();if(index>=line.length){[timer invalidate];lineReveal=nil;}
        }];
    });
}
