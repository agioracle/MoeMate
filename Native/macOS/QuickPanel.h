#include "RadialArt.h"
#include "MenuSurface.h"
// Views retain the original command tree. Never derive commands from translated labels.
@interface PanelScroller : NSScroller
@end
@implementation PanelScroller
+(BOOL)isCompatibleWithOverlayScrollers{return YES;}
-(void)drawKnobSlotInRect:(NSRect)r highlight:(BOOL)highlight {}
-(void)drawKnob {
    NSRect knob=[self rectForPart:NSScrollerKnob];
    knob.origin.x=floor(NSMidX(self.bounds))-2;knob.size.width=4;
    pill(knob,2,self.isEnabled?ink(0x3d4660):ink(0x192133));
}
@end
@interface PetalWindow : NSPanel
@end
@implementation PetalWindow
-(BOOL)canBecomeKeyWindow{return YES;}
-(void)resignKeyWindow{[super resignKeyWindow];if(self.visible)[self orderOut:nil];}
@end

@interface WheelButton : NSButton
@property(nonatomic) NSInteger slot,count;
@property(nonatomic) BOOL selected,compact;
@property(nonatomic,copy) NSString *shortcut,*summary;
@property(nonatomic,strong) NSMenuItem *row;
@end
@implementation WheelButton
-(NSString *)view:(NSView *)view stringForToolTip:(NSToolTipTag)tag point:(NSPoint)point userData:(void *)data {
    return self.title;
}
-(NSView *)hitTest:(NSPoint)point {
    if(!_row){
        // NSView hit testing uses parent coordinates. NSButton drawing starts at the top.
        NSPoint local=ringLocal(point,((RingFace *)self.superview).projection);
        CGFloat x=local.x-150,y=local.y-150,r=hypot(x,y);
        CGFloat a=atan2(x,-y);if(a<0)a+=2*M_PI;
        if(r<86 || r>150 || floor(a*_count/(2*M_PI))!=_slot)return nil;
    }
    return [super hitTest:point];
}
-(void)mouseEntered:(NSEvent *)event {
    if(!_row && ![self hitTest:[self.superview convertPoint:event.locationInWindow fromView:nil]])return;
    if(self.enabled)[NSApp sendAction:@selector(hover:) to:self.target from:self];
}
-(void)mouseMoved:(NSEvent *)event {if(!_row && !_selected)[self mouseEntered:event];}
-(void)updateTrackingAreas {
    [super updateTrackingAreas];
    for(NSTrackingArea *area in self.trackingAreas)if(area.owner==self)[self removeTrackingArea:area];
    [self addTrackingArea:[[NSTrackingArea alloc] initWithRect:NSZeroRect options:NSTrackingMouseEnteredAndExited|NSTrackingMouseMoved|NSTrackingActiveAlways|NSTrackingInVisibleRect owner:self userInfo:nil]];
}
-(void)setSelected:(BOOL)value{
    if(_selected==value)return;
    if(_row && self.layer)starDissolve(self);
    _selected=value;self.needsDisplay=YES;
}
-(void)drawRect:(NSRect)dirty {
    NSRect r=self.bounds;CGFloat w=NSWidth(r);
    BOOL hot=self.enabled && (_selected || self.highlighted);
    NSColor *fg=hot?ink(0x534531):plum();
    if(_row){
        if(_compact){
            pill(r,17,hot?ink(0xffedc9):ivory());starLine(r,17,rim());
            if([_row.representedObject isEqual:@"characterPage"]){
                panelCaption(self.title,NSMakeRect(6,0,w-29,30),largeType?15:14,0);
                caption(@"›",NSMakeRect(w-27,1,20,28),20,accent(),NSTextAlignmentCenter);
                return;
            }
            NSString *value=@"—";
            for(NSMenuItem *option in _row.submenu.itemArray)
                if(option.state==NSControlStateValueOn)value=option.title;
            panelCaption(value.uppercaseString,NSMakeRect(4,0,w-30,35),largeType?14:10.6,1.75);
            NSBezierPath *arrow=[NSBezierPath bezierPath];
            [arrow moveToPoint:NSMakePoint(w-25,14)];[arrow lineToPoint:NSMakePoint(w-19,20)];[arrow lineToPoint:NSMakePoint(w-13,14)];
            [plum() setStroke];arrow.lineWidth=2;arrow.lineJoinStyle=NSLineJoinStyleRound;arrow.lineCapStyle=NSLineCapStyleRound;[arrow stroke];return;
        }
        if(hot){
            pill(NSInsetRect(r,0,1),10,self.highlighted?gold():ink(0xffe8b9));
            pill(NSMakeRect(4,11,3,22),1.5,accent());
        }else pill(NSMakeRect(14,NSMaxY(r)-.5,w-30,.5),0,ink(0xe3d9c6));
        BOOL toggle=[_row.representedObject hasPrefix:@"rule:"] || [@[@"fold",@"fx:restore",@"dance:sync",@"pin",@"pass",@"track",@"random",@"autoFace",@"wander",@"nearby",@"night",@"idleSaver",@"large",@"lock",@"sway",@"inertia",@"masculine",@"autonomous",@"entrance",@"interact",@"propToy",@"dance:listen",@"dance:manual",@"dance:queue",@"dance:pause",@"dance:cycle",@"light:ambient",@"light:day",@"light:bloom",@"light:ao",@"fx:sound",@"fx:trail",@"login"] containsObject:_row.representedObject?:@""];
        BOOL on=_row.state==NSControlStateValueOn;
        if(toggle){
            starSwitch(NSMakePoint(w-50,22),on,self.enabled);
        }else if(on){
            // Radio-style choices (quality, language, etc.) are not switches.
            NSBezierPath *check=[NSBezierPath bezierPath];
            [check moveToPoint:NSMakePoint(w-40,22)];
            [check lineToPoint:NSMakePoint(w-35,27)];
            [check lineToPoint:NSMakePoint(w-24,16)];
            check.lineWidth=2.5;check.lineJoinStyle=NSLineJoinStyleRound;check.lineCapStyle=NSLineCapStyleRound;
            [jade() setStroke];[check stroke];
        }
        CGFloat titleWidth=w-75;
        if(!toggle && !on && _summary.length){
            titleWidth=w-184;
            pill(NSMakeRect(w-164,7,151,30),15,ink(0xebe3cf));
            caption(_summary,NSMakeRect(w-153,10,116,22),largeType?15:13,plum(),NSTextAlignmentLeft);
        }
        caption(self.title,NSMakeRect(14,9,titleWidth,24),largeType?17:15,self.enabled?fg:ink(0x80796b),NSTextAlignmentLeft);
        BOOL drill=_row.submenu || [_row.representedObject hasPrefix:@"chatSettings"] || [_row.representedObject hasSuffix:@"Page"];
        if(!toggle && !on)caption(drill?@"›":_shortcut?:@"",NSMakeRect(w-58,drill?7:12,42,28),drill?21:14,accent(),NSTextAlignmentRight);
        return;
    }
    CGFloat step=360./_count;
    CGFloat start=_slot*step;

    CGFloat angle=(start+step*.5)*M_PI/180.;
    [NSGraphicsContext saveGraphicsState];
    NSAffineTransform *pose=[NSAffineTransform transform];
    [pose translateXBy:150+118*sin(angle) yBy:150-118*cos(angle)];
    CGFloat size=self.highlighted?29:hot?36:32;
    [pose scaleBy:size/24];[pose translateXBy:-12 yBy:-12];[pose concat];
    starIcon(self.tag,self.enabled?(hot?ink(0x534531):ivory()):ink(0x989eb1));
    [NSGraphicsContext restoreGraphicsState];
}
@end

static NSMenuItem *commandIn(NSMenu *tree,NSString *action){
    for(NSMenuItem *item in tree.itemArray){
        if([item.representedObject isEqual:action])return item;
        if(item.submenu){
            NSMenuItem *match=commandIn(item.submenu,action);
            if(match)return match;
        }
    }
    return nil;
}
#include "RoleMessages.h"
#include "DanceSurface.h"
#include "SettingsTile.h"
static NSArray *sectionTitles(void){
    return @[@"Character",@"Chat",@"Actions",@"Wardrobe",@"Motions",@"Dance",@"Desktop",@"Settings"];
}

static NSArray<NSNumber *> *defaultSlots(void){return @[@7,@8,@5,@1,@9,@2,@10,@11];}
static NSArray<NSNumber *> *wheelSlots(void){
    NSArray *order=menuStats[@"wheelOrder"];
    if([order isKindOfClass:NSArray.class] && order.count==8 && [[NSSet setWithArray:order] isEqual:[NSSet setWithArray:defaultSlots()]])return order;
    return defaultSlots();
}
static NSString *slotName(NSInteger tag){
    return tr(@[@"Character",@"Chat",@"Food & toys",@"Wardrobe",@"Motions",@"Dance",@"Desktop",@"Settings",@"Expressions",@"Reminders",@"Switch character",@"Large view",@"Leave window"][tag]);
}
@interface SlotTile : NSButton
@property(nonatomic) NSInteger command;
@end
@implementation SlotTile
-(void)drawRect:(NSRect)dirty{
    NSRect r=NSInsetRect(self.bounds,1,1);
    BOOL active=self.highlighted || self.state==NSControlStateValueOn;
    pill(r,12,active?ink(0xffedc9):ivory());starLine(r,12,active?accent():rim());
    [NSGraphicsContext saveGraphicsState];
    NSAffineTransform *icon=[NSAffineTransform transform];[icon translateXBy:NSMidX(r)-12 yBy:14];[icon concat];
    starIcon(_command,active?accent():plum());[NSGraphicsContext restoreGraphicsState];
    caption(self.title,NSMakeRect(4,46,NSWidth(r)-6,22),14,plum(),NSTextAlignmentCenter);
}
@end
@interface StarHint : NSView
@property(nonatomic,copy) NSString *text;
@end
@implementation StarHint
-(void)drawRect:(NSRect)dirty{
    pill(self.bounds,13,ink(0x1e2b44));starLine(self.bounds,13,rim());
    starDiamond(NSMakePoint(12,13),4,gold());
    starDiamond(NSMakePoint(NSWidth(self.bounds)-12,13),4,gold());
    caption(_text,NSInsetRect(self.bounds,20,4),13,ivory(),NSTextAlignmentCenter);
}
@end
@interface QuickPanel : NSObject
@property(nonatomic,strong) NSPanel *hint;
@property(nonatomic,strong) CharmTabs *tabs;
@property(nonatomic) NSInteger swapSlot;
@end
@interface QuickPanel ()
@property(nonatomic,strong) NSPanel *window;
@property(nonatomic,strong) NSMutableArray<WheelButton *> *buttons,*rows;
@property(nonatomic,strong) NSTextField *heading,*stats;
@property(nonatomic,strong) RingFace *garden;
@property(nonatomic,strong) NSView *sheet;
@property(nonatomic,strong) NSMutableArray<NSButton *> *navigation;
@property(nonatomic,strong) DanceSurface *player;
@property(nonatomic) BOOL options;
@property(nonatomic) NSPoint center,tilt,pointer;
@property(nonatomic) double elapsed,lastTick;
@property(nonatomic) NSUInteger serial;
@property(nonatomic,strong) NSScrollView *scroll;
@property(nonatomic,strong) NSMutableArray<NSString *> *path;
@property(nonatomic,strong) GardenItem *frontRule;
@property(nonatomic) NSInteger index,section,cursor,returnTab,sourceRow;
@property(nonatomic) BOOL returning;
@property(nonatomic,copy) NSString *librarySelection;
@end
@implementation QuickPanel
-(void)showHint{
    if(!_window.visible || _section>=0 || _index<0 || _index>=_buttons.count){
        if(_hint.parentWindow)[_window removeChildWindow:_hint];
        [_hint orderOut:nil];return;
    }
    if(!_hint){
        _hint=[[NSPanel alloc] initWithContentRect:NSMakeRect(0,0,100,26) styleMask:NSWindowStyleMaskBorderless|NSWindowStyleMaskNonactivatingPanel backing:NSBackingStoreBuffered defer:NO];
        _hint.contentView=[[StarHint alloc] initWithFrame:_hint.contentView.bounds];
        _hint.opaque=NO;_hint.backgroundColor=NSColor.clearColor;_hint.hasShadow=NO;
        _hint.ignoresMouseEvents=YES;_hint.animationBehavior=NSWindowAnimationBehaviorNone;
    }
    NSString *name=_buttons[_index].title;
    CGFloat width=MAX(84,MIN(220,ceil([name sizeWithAttributes:@{NSFontAttributeName:panelFont(13)}].width)+46));
    NSRect screen=_window.screen.visibleFrame;
    CGFloat y=NSMinY(_window.frame)-32;
    if(y<NSMinY(screen))y=NSMaxY(_window.frame)+6;
    [_hint setFrame:NSMakeRect(round(MAX(NSMinX(screen),MIN(NSMaxX(screen)-width,NSMidX(_window.frame)-width/2))),y,width,26) display:NO];
    ((StarHint *)_hint.contentView).text=name;_hint.contentView.needsDisplay=YES;
    if(!_hint.parentWindow)[_window addChildWindow:_hint ordered:NSWindowAbove];
    if(!_hint.visible)[_hint orderFront:nil];
}
-(void)mark {
    if(_garden.selectedSlot!=_index){_garden.selectedSlot=_index;[self showHint];_garden.needsDisplay=YES;}
    for(WheelButton *b in _buttons)b.selected=b.slot==_index;
}
-(void)hover:(WheelButton *)button {
    if(button.row){
        _cursor=button.tag;
        for(WheelButton *b in _rows)b.selected=b==button;
    }else{_index=button.slot;[self mark];}
}
-(void)back:(id)sender {
    [_window makeFirstResponder:nil];
    _returning=YES;
    if(_options && !_path.count){_options=NO;[self render:NO];return;}
    if(_path.count){[_path removeLastObject];[self render:NO];}
    else if(_section>=0 && _returnTab>=0){
        _section=7;_tabs.selectedSegment=_returnTab;_returnTab=-1;
        [self render:NO];
    }else{
        // The root view maps 300 design units to the actual backing pixels.
        // A transform animation on that layer overrides AppKit's Retina mapping.
        ++_serial;
        [CATransaction begin];[CATransaction setDisableActions:YES];
        [_window.contentView.layer removeAnimationForKey:@"radialFade"];
        _sheet.hidden=YES;_section=-1;[self buildRing];[self place:YES];
        _garden.hidden=NO;[self mark];
        [_window.contentView layoutSubtreeIfNeeded];
        [CATransaction commit];
    }
}
-(void)dismiss:(id)sender {if(_window.visible)eventSounds|=2;[_window makeFirstResponder:nil];++_serial;[_window.contentView.layer removeAnimationForKey:@"radialFade"];[_window orderOut:nil];}
-(void)shrink {
    [_hint orderOut:nil];
    if(_section>=0 || !canAnimate()){[self dismiss:nil];return;}
    NSUInteger ticket=++_serial;
    // Fade only. Keep the root transform owned by AppKit even during dismissal.
    CABasicAnimation *fade=[CABasicAnimation animationWithKeyPath:@"opacity"];
    fade.fromValue=@1;fade.toValue=@0;fade.duration=.18;
    fade.timingFunction=[CAMediaTimingFunction functionWithName:kCAMediaTimingFunctionEaseOut];
    fade.removedOnCompletion=NO;fade.fillMode=kCAFillModeForwards;
    [_window.contentView.layer addAnimation:fade forKey:@"radialFade"];
    dispatch_after(dispatch_time(DISPATCH_TIME_NOW,180*NSEC_PER_MSEC),dispatch_get_main_queue(),^{
        if(ticket==self.serial)[self dismiss:nil];
    });
}
// A panel may outlive the visible menu. Snapshot values, never old menu items.
-(dispatch_block_t)bookmark {
    __weak QuickPanel *owner=self;
    NSInteger section=_section,tab=_tabs.selectedSegment,origin=_returnTab,source=_sourceRow,cursor=_cursor,swap=_swapSlot;
    BOOL options=_options;
    NSArray *path=_path.copy;
    NSPoint offset=_scroll.contentView.bounds.origin;
    NSMenuItem *item=cursor>=0 && cursor<_rows.count?_rows[cursor].row:nil;
    NSString *command=item.representedObject,*identifier=item.identifier;
    return ^{
        QuickPanel *panel=owner;
        if(!panel || !pet || hidden || suppressed || stageMode==2)return;
        [NSApp activateIgnoringOtherApps:YES];
        ++panel.serial;[panel.window.contentView.layer removeAnimationForKey:@"radialFade"];
        panel.returnTab=origin;panel.sourceRow=source;panel.swapSlot=swap;
        panel.options=options;panel.section=section;panel.tabs.selectedSegment=tab;
        [panel.path setArray:path];
        if(section<0){
            [panel back:nil];
        }else{
            panel.window.hasShadow=YES;panel.garden.hidden=YES;panel.sheet.hidden=NO;
            panel.returning=YES;[panel render:NO];
            if([panel.path isEqualToArray:path]){
                for(WheelButton *row in panel.rows){
                    if(command?[row.row.representedObject isEqual:command]:[row.row.identifier isEqual:identifier]){
                        [panel hover:row];break;
                    }
                }
                [panel.scroll.documentView scrollPoint:offset];
            }
            [panel place:YES];
        }
        [panel.window makeKeyAndOrderFront:nil];
    };
}
-(void)launchPanel:(NSString *)command {
    dispatch_block_t restore=[self bookmark];
    [self dismiss:nil];
    queueRoute(command,^(PetalPanel *child){child.returnAction=restore;});
}
-(void)activate:(WheelButton *)button {
    NSMenuItem *item=button.row;
    eventSounds|=item.submenu?16:([@[@"pin",@"pass",@"track",@"fx:sound",@"fx:trail",@"dance:listen",@"dance:queue",@"dance:sync",@"bubbles",@"large",@"lock",@"autoFace",@"night",@"wander",@"fx:restore"] containsObject:item.representedObject?:@""]?4:64);
    _cursor=button.tag;
    if([item.representedObject isEqual:@"messages"]){
        dispatch_block_t previous=[self bookmark];[self dismiss:nil];
        if(!roleMessages)roleMessages=[RoleMessages new];
        roleMessages.restore=previous;[roleMessages list];[roleMessages.window makeKeyAndOrderFront:nil];return;
    }
    if([item.identifier isEqual:@"Hide for apps"])populateVisibility();
    if([item.identifier isEqual:@"Content packs"]){
        dispatch_block_t restore=[self bookmark];[self dismiss:nil];
        if(!shelf)shelf=[PackShelf new];[shelf open:restore];return;
    }
    if([item.identifier isEqual:@"When these apps run"])populateAudioRules();
    if(item.submenu){if(!_path.count && _section==7)_sourceRow=button.tag;[_path addObject:item.representedObject?:item.identifier?:item.title];[self render:NO];return;}
    NSString *action=item.representedObject;
    if(!action)return;
    if(_section==0){
        if([action isEqual:@"petWindows"]){
            [_path addObject:action];[self render:NO];return;
        }
        if([action hasPrefix:@"spawn:"]){
            NSString *key=[action substringFromIndex:6];
            launchWindow(key,[key isEqual:@"demo"]?(menuStats[@"builtinName"]?:@"Orbit"):commandIn(menu,key).title);
            [self drawWindows:CGFLOAT_MAX];return;
        }
        if([action hasPrefix:@"pet:"]){
            windowCommand(action);[self render:YES];return;
        }
        if([action hasPrefix:@"select:"] && [menuStats[@"portraits"][action][@"missing"] boolValue]){
            GardenItem *locate=[GardenItem new];locate.representedObject=[@"locate:" stringByAppendingString:[action substringFromIndex:7]];
            dispatch_block_t restore=[self bookmark];
            [self dismiss:nil];[drop choose:locate cancelled:restore];return;
        }
        if([action isEqual:@"keepProfile"]){[self back:nil];return;}
        if([action hasPrefix:@"remove:"]){
            [_path removeAllObjects];[self render:NO];[drop choose:item];return;
        }
        if([action isEqual:@"demo"] || [action hasPrefix:@"select:"]){
            if(![menuStats[@"busy"] boolValue]){
                if(item.state!=NSControlStateValueOn)[drop choose:item];
            }
            return;
        }
        if([action isEqual:@"cancel"]){[drop choose:item];return;}
    }
    NSNumber *destination=@{@"characterPage":@0,@"wardrobePage":@3,@"motionsPage":@4,@"desktopPage":@6}[action];
    if(destination){
        NSInteger source=_tabs.selectedSegment;
        _sourceRow=button.tag;_returnTab=source;_section=destination.integerValue;
        [_path removeAllObjects];[self render:NO];return;
    }
    if([@[@"tour",@"appearance",@"resetSettings",@"character",@"studio",@"editor",@"tuning",@"chat",@"countdown",@"reminders",@"guide"] containsObject:action] ||
       [action isEqual:@"chatSettings"] || [action hasPrefix:@"chatSettings:"]){
        [self launchPanel:action];return;
    }
    BOOL stay=[action hasPrefix:@"rule:"] || [action isEqual:@"rules-clear"] || [action isEqual:@"fold"] || [action hasPrefix:@"audioRule:"] || [@[@"dance:sync",@"dance:listen",@"dance:queue",@"fx:sound",@"fx:trail",@"pin",@"pass",@"track",@"idleSaver",@"random",@"nearby",@"night",@"autoFace",@"wander",@"entrance",@"autonomous",@"sway",@"inertia",@"lock",@"masculine",@"propToy"] containsObject:action];
    for(NSString *prefix in @[@"light:",@"size:",@"height:",@"edge:",@"anchor:",@"depth:",@"speed:",@"timeout:",@"interval:",@"fps:",@"face:",@"fx:theme:",@"wear:tint:",@"wear:mesh:"])
        if([action hasPrefix:prefix])stay=YES;
    if(stay){[drop choose:item];return;}
    dispatch_block_t restore=[self bookmark];
    [self dismiss:nil];[drop choose:item cancelled:restore];
}
-(void)place:(BOOL)initial {
    if(_section>=0){dockWindow(_window,_sheet.frame.size,initial);return;}
    NSRect actor=pet.frame;
    NSScreen *display=pet.screen?:NSScreen.mainScreen;
    NSRect screen=display.visibleFrame;
    CGFloat scale=MAX(1,display.backingScaleFactor),diameter=300/scale,edge=170/scale;
    NSPoint target=NSMakePoint(NSMinX(actor)+ringHead.x*NSWidth(actor),NSMinY(actor)+ringHead.y*NSHeight(actor));
    target.x=MAX(NSMinX(screen)+edge,MIN(NSMaxX(screen)-edge,target.x));
    target.y=MAX(NSMinY(screen)+edge,MIN(NSMaxY(screen)-edge,target.y));
    if(initial){
        _pointer=NSMakePoint(-CGFLOAT_MAX,-CGFLOAT_MAX);_center=target;_tilt=NSZeroPoint;_lastTick=CACurrentMediaTime();
        _garden.projection=_garden.layer.transform=CATransform3DIdentity;_garden.alpha=0;_garden.spread=0;_garden.needsDisplay=YES;
        _window.hasShadow=NO;
    }else{
        CGFloat gain=canAnimate()?smoothStepAtRate(.025,_elapsed):1;
        _center.x+=(target.x-_center.x)*gain;
        _center.y+=(target.y-_center.y)*gain;
    }
    NSRect r=NSMakeRect(round(_center.x-diameter/2),round(_center.y-diameter/2),diameter,diameter);
    if(!NSEqualRects(_window.frame,r)){
        if(NSEqualSizes(_window.frame.size,r.size))[_window setFrameOrigin:r.origin];
        else [_window setFrame:r display:NO];
    }
    NSRect design=NSMakeRect(0,0,300,300);
    if(!NSEqualRects(_window.contentView.bounds,design)){
        _window.contentView.bounds=design;
        _garden.needsDisplay=YES;
    }
}
-(void)tick:(NSPoint)p time:(double)now {
    _elapsed=now-_lastTick;_lastTick=now;
    [self place:NO];
    NSRect screen=(_window.screen?:NSScreen.mainScreen).visibleFrame;
    CGFloat gain=canAnimate()?smoothStepAtRate(.54,_elapsed):1;
    CGFloat limit=canAnimate()?M_PI/12:0;
    CGFloat dx=(p.x-_center.x)/MAX(1,_center.x-NSMinX(screen));
    CGFloat dy=(p.y-_center.y)/MAX(1,_center.y-NSMinY(screen));
    _tilt.x+=(limit*MAX(-1,MIN(1,dx))-_tilt.x)*gain;
    _tilt.y+=(limit*MAX(-1,MIN(1,dy))-_tilt.y)*gain;
    CATransform3D t=CATransform3DIdentity;t.m34=-1./1300;
    t=CATransform3DRotate(t,_tilt.x,0,1,0);
    t=CATransform3DRotate(t,_tilt.y,1,0,0);
    // The layer is AppKit-owned and its anchor can be at a corner. Rotate about
    // the visible center without changing AppKit's layout or hit coordinates.
    CGPoint pivot=_garden.layer.anchorPoint;
    CGFloat cx=(.5-pivot.x)*300,cy=(.5-pivot.y)*300;
    CATransform3D centered=CATransform3DConcat(CATransform3DMakeTranslation(-cx,-cy,0),t);
    centered=CATransform3DConcat(centered,CATransform3DMakeTranslation(cx,cy,0));
    [CATransaction begin];[CATransaction setDisableActions:YES];
    _garden.projection=t;_garden.layer.transform=centered;
    [CATransaction commit];
    if(!_buttons.count)return;
    if(!NSEqualPoints(_pointer,p)){
        _pointer=p;
        NSPoint pos=ringLocal([_garden convertPoint:[_window convertPointFromScreen:p] fromView:nil],t);
        CGFloat x=pos.x-150,y=150-pos.y;
        if(hypot(x,y)>=86){
            CGFloat theta=atan2(x,y);if(theta<0)theta+=2*M_PI;
            _index=MIN((NSInteger)_buttons.count-1,(NSInteger)floor(theta*_buttons.count/(2*M_PI)));
            [self mark];
        }else{_garden.alpha=0;_garden.needsDisplay=YES;_index=-1;[self mark];}
    }
    if(_index<0)return;
    CGFloat angle=360.*(_index+.5)/_buttons.count;
    CGFloat delta=remainder(angle-_garden.indicator,360);
    _garden.spread+=(1-_garden.spread)*(canAnimate()?smoothStepAtRate(.2,_elapsed):1);
    _garden.indicator=remainder(_garden.indicator+delta*gain,360);_garden.alpha+=(1-_garden.alpha)*gain;
    if(fabs(delta)>.001 || _garden.alpha<.999 || _garden.spread<.9999)_garden.needsDisplay=YES;
}
-(void)openSection:(NSInteger)section {
    ++_serial;[_window.contentView.layer removeAnimationForKey:@"radialFade"];_window.hasShadow=YES;
    _options=NO;_returning=NO;_returnTab=-1;_sourceRow=-1;_tabs.selectedSegment=0;_swapSlot=-1;_section=section;[self showHint];[_path removeAllObjects];
    if(_section==1){_section=-1;[self launchPanel:@"chat"];return;}
    _garden.hidden=YES;_sheet.hidden=NO;[self place:YES];[self.window.contentView layoutSubtreeIfNeeded];starArrive(_sheet);[self render:NO];
}
-(void)choose:(NSControl *)sender {
    NSInteger tag=sender.tag;
    if(tag<8 || tag==10){[self openSection:tag==10?0:tag];return;}
    if(tag==8 || tag==9){[self launchPanel:tag==8?@"editor":@"reminders"];return;}
    [self dismiss:nil];
    if(tag==11)queue(@"stage");
    if(tag==12 && snapped)detach();
}
-(void)buildRing {
    for(NSView *b in _buttons)[b removeFromSuperview];
    _buttons=[NSMutableArray new];
    NSMutableArray *order=[wheelSlots() mutableCopy];
    if(snapped || stageMode){
        NSSet *allowed=[NSSet setWithArray:stageMode?@[@1,@9,@11]:@[@7,@8,@1,@9,@10]];
        for(NSNumber *tag in order.copy)if(![allowed containsObject:tag])[order removeObject:tag];
        if(snapped && !stageMode)[order addObject:@12];
    }else if(commandIn(menu,@"wear:undress").state==NSControlStateValueOn)[order insertObject:@3 atIndex:3];
    for(NSNumber *command in order){
        NSInteger tag=command.integerValue;
        WheelButton *b=[WheelButton buttonWithTitle:slotName(tag) target:self action:@selector(choose:)];
        b.frame=self.garden.bounds;b.tag=tag;b.slot=self.buttons.count;b.count=order.count;
        b.bordered=NO;b.accessibilityLabel=b.title;


        if(tag==8)b.enabled=commandIn(menu,@"editor")!=nil;
        [self.garden addSubview:b];[self.buttons addObject:b];

    }
    _index=-1;_garden.needsDisplay=YES;
}
-(void)selectTab:(id)sender{
    _swapSlot=-1;[_path removeAllObjects];[self render:NO];
}
-(void)swap:(SlotTile *)sender{
    if(_swapSlot<0){_swapSlot=sender.tag;sender.state=NSControlStateValueOn;return;}
    NSMutableArray *order=[wheelSlots() mutableCopy];
    [order exchangeObjectAtIndex:_swapSlot withObjectAtIndex:sender.tag];
    _swapSlot=-1;
    // Keep the popover usable until Unity returns the saved preference.
    NSMutableDictionary *updated=menuStats.mutableCopy;updated[@"wheelOrder"]=order;menuStats=updated;
    queue([@"wheelOrder:" stringByAppendingString:[order componentsJoinedByString:@","]]);
    [self render:YES];
}
-(void)drawSlots:(NSView *)body top:(CGFloat)y{
    menuText(body,tr(@"Select two slots to swap"),NSMakeRect(8,y-42,414,32),16,0);
    NSArray *order=wheelSlots();
    for(NSInteger i=0;i<8;i++){
        NSInteger tag=[order[i] integerValue];
        SlotTile *tile=[SlotTile buttonWithTitle:slotName(tag) target:self action:@selector(swap:)];
        tile.command=tag;tile.tag=i;tile.bordered=NO;tile.state=_swapSlot==i;
        tile.frame=NSMakeRect(6+140*(i%3),y-130-89*(i/3),132,78);
        tile.accessibilityLabel=tile.title;[body addSubview:tile];
    }
}
-(NSString *)summaryForItem:(NSMenuItem *)item {
    NSString *action=item.representedObject;
    if([action isEqual:@"appearance"])return tr(@[@"Indigo",@"Teal",@"Orange"][MIN(2,[menuStats[@"theme"] unsignedIntegerValue])]);
    if([item.identifier isEqual:@"Hide for apps"])return @(blocked.count).stringValue;
    if([action isEqual:@"chatSettings"])return menuStats[@"chatModel"];
    if([action isEqual:@"chatSettings:speech"])return tr(@[@"Off",@"macOS",@"GPT-SoVITS"][MAX(0,MIN(2,[menuStats[@"speechMode"] integerValue]))]);
    if([action isEqual:@"chatSettings:events"])return tr([menuStats[@"linked"] boolValue]?@"On":@"Off");
    // Only radio choices have a single value. Toggles inside a category do not.
    NSString *choice=nil;
    for(NSMenuItem *option in item.submenu.itemArray){
        if(option.submenu || (![option.representedObject containsString:@":"] && ![option.representedObject isEqual:@"demo"]))return nil;
        if(option.state==NSControlStateValueOn){
            if(choice)return nil;
            choice=option.title;
        }
    }
    return choice;
}
-(NSArray *)entries {
    // New unclassified functions remain accessible under Settings.
    NSMutableArray *list=[NSMutableArray new];
    for(NSMenuItem *original in menu.itemArray){
        GardenItem *item=original==appRule?_frontRule:(GardenItem *)original;
        if(!item || item.hidden || item.separatorItem || [item.representedObject isEqual:@"wheel"])continue;
        NSArray *areas=@[@"character",@"chat",@"actions",@"wardrobe",@"motions",@"dance",@"desktop",@"settings"];
        NSUInteger group=item.section?[areas indexOfObject:item.section]:NSNotFound;
        if((group==NSNotFound?7:group)!=_section)continue;
        if(item.expand && item.submenu)[list addObjectsFromArray:item.submenu.itemArray];
        else if(item.representedObject || item.submenu)[list addObject:item];
        else if(_section==7)[list addObject:item];
    }
    if(_section==7){
        if(menuStats[@"fps"] && _tabs.selectedSegment==4){
            for(NSString *action in @[@"character",@"studio"]){
                NSMenuItem *link=commandIn(menu,action);
                if(link)[list addObject:link];
            }
        }
        for(NSNumber *section in @[@4,@6,@3]){
            GardenItem *tab=[GardenItem new];tab.identifier=sectionTitles()[section.integerValue];tab.title=tr(tab.identifier);
            tab.representedObject=section.integerValue==3?@"wardrobePage":section.integerValue==4?@"motionsPage":@"desktopPage";
            [list addObject:tab];
        }
    }
    if(_section!=7){
        if(_section==2){
            for(GardenItem *option in list.copy){
                if([option.identifier isEqual:@"Custom prop    T"] && !option.representedObject)[list removeObject:option];
            }
        }
        if(!menuStats[@"fps"])return list;
        switch(_section){
            case 0:return list;
            case 2:return [self group:list by:@[
                @[@"Actions",@"Pet / hold hands    I",@"Smile    H",@"Next pose    N",@"Walk",@"Sleep    S",@"Wake / Stop    W"],
                @[@"Food & toys",@"Berry smoothie    F",@"Strawberry cake    C",@"Bouncy ball    B",@"Put away    Esc",@"Custom prop    T"]]];
            case 3:return [self group:list by:@[
                @[@"Wardrobe",@"Outfits",@"Skinned clothing",@"Clothing layers",@"Fabric tint",@"Attach GLB…",@"Content packs"],
                @[@"Design",@"Body proportions",@"Expressions",@"Lighting & quality",@"Parts & colors"],
                @[@"Edit",@"Undo",@"Reset outfit"]]];
            case 4:
                if(_returnTab==4 && commandIn(menu,@"studio"))[list removeObject:commandIn(menu,@"studio")];
                return [self group:list by:@[
                    @[@"Motions",@"Manage motions…    P",@"Motion pools",@"Parameters    U"],
                    @[@"Timing",@"Walk speed",@"Idle pose interval",@"Auto sleep"],
                    @[@"Pose",@"Rig response",@"Entrance bow",@"Drag sway",@"Hair inertia",@"Masculine stance"]]];
            case 6:return [self group:list by:@[
                @[@"Window",@"Lock position",@"Click through clear areas",@"Large view    V",@"Screen saver"],
                @[@"Seat",@"Snap to window",@"Find nearby window",@"Window pose",@"Seat position"],
                @[@"Visibility",@"Hide at screen edge",@"Hide for apps",@"Hide / Show",@"Return to main screen"]]];
            default:return list;
        }
    }
    BOOL full=menuStats[@"fps"]!=nil;
    if(full){
        GardenItem *quality=(id)menuSource(menu,@"Quality");
        if(quality)[list addObject:quality];
        if(_tabs.selectedSegment==3)return @[];
        if(_tabs.selectedSegment==2){
            NSMutableArray *choices=[NSMutableArray arrayWithObject:tr(@"Chat")];
            NSMenuItem *chat=commandIn(menu,@"chat");
            if(chat)[choices addObject:chat];
            [choices addObject:tr(@"Chat settings")];
            NSArray *actions=@[@"chatSettings",@"chatSettings:speech",@"chatSettings:events"];
            for(NSInteger i=0;i<3;i++){
                GardenItem *item=[GardenItem new];item.identifier=@[@"Connection",@"Speech",@"Events"][i];
                item.title=tr(item.identifier);item.representedObject=actions[i];[choices addObject:item];
            }
            NSMenuItem *custom=commandIn(menu,@"messages");
            if(custom)[choices addObject:custom];
            NSMenuItem *reminder=commandIn(menu,@"reminders");
            if(reminder){
                [choices addObject:tr(@"Reminders")];[choices addObject:reminder];
                for(NSString *name in @[@"countdown",@"say",@"dismiss"]){
                    NSMenuItem *option=commandIn(menu,name);
                    if(option)[choices addObject:option];
                }
            }
            return choices;
        }
        NSMutableArray *filtered=[NSMutableArray new];
        for(GardenItem *item in list){
            if([@[@"messages",@"pin",@"track",@"wander",@"chatSettings"] containsObject:item.representedObject?:@""])continue;
            BOOL general=[@[@"Language",@"Quality",@"Large text",@"Theme",@"Open at login",@"Quick start",@"Reset settings"] containsObject:item.identifier?:@""];
            BOOL sound=[@[@"Voice & effects",@"Sound effects",@"Pointer trail",@"Sparkles"] containsObject:item.identifier?:@""];
            NSInteger page=general?0:sound?1:4;
            if([item.identifier isEqual:@"Reminders & messages…    R"])continue;
            if(page==_tabs.selectedSegment)[filtered addObject:item];
        }
        if(_tabs.selectedSegment==4)return filtered;
        list=filtered;
    }
    return [self group:list by:@[
        @[@"General settings",@"Language",@"Quality",@"Large text"],
        @[@"General",@"Theme",@"Open at login",@"Quick start",@"Reset settings"],
        @[@"Audio effects",@"Sound effects",@"Sparkles",@"Pointer trail",@"Voice & effects"],
        @[@"MoeMate",@"Quick start",@"Model details",@"Quit MoeMate"]
    ]];
}
// Match source IDs only. Preserve user-named assets and unclassified commands.
-(NSArray *)group:(NSMutableArray *)list by:(NSArray *)categories {
    NSMutableArray *grouped=[NSMutableArray new];
    for(NSArray *group in categories){
        NSMutableArray *matches=[NSMutableArray new];
        for(NSString *key in [group subarrayWithRange:NSMakeRange(1,group.count-1)]){
            for(GardenItem *item in list)if(!item.literal && [item.identifier isEqual:key])[matches addObject:item];
        }
        if(!matches.count)continue;
        NSString *heading=tr(group.firstObject);
        if([group.firstObject isEqual:@"Food & toys"] && menuStats[@"fullness"])
            heading=[NSString stringWithFormat:@"%@     ·     %@ %@%%",heading,tr(@"Fullness"),menuStats[@"fullness"]];
        [grouped addObject:heading];
        [grouped addObjectsFromArray:matches];[list removeObjectsInArray:matches];
    }
    if(list.count && grouped.count && _section!=7 && _section!=0 && _section!=6)[grouped addObject:tr(@"More")];
    [grouped addObjectsFromArray:list];
    return grouped;
}
-(void)tool:(NSButton *)sender {
    NSString *action=sender.identifier;
    queue(action);
}
-(void)inlineChange:(NSSlider *)sender {
    eventSounds|=8;
    queue([sender.identifier stringByAppendingFormat:@":%ld",lround(sender.doubleValue)]);
}
-(void)mainControls:(NSView *)body top:(CGFloat)y {
    BOOL sound=_tabs.selectedSegment==1;
    if(!sound){
        menuBlock(body,y-215,215);
        menuText(body,tr(@"Character"),NSMakeRect(22,y-39,190,25),19,1);
        GardenItem *library=[GardenItem new];
        library.title=tr(@"Characters");library.representedObject=@"characterPage";
        WheelButton *link=[WheelButton buttonWithTitle:library.title target:self action:@selector(activate:)];
        link.tag=_rows.count;link.row=library;link.bordered=NO;link.compact=YES;
        link.frame=NSMakeRect(232,y-38,172,30);link.accessibilityLabel=library.title;
        [body addSubview:link];[_rows addObject:link];
        NSInteger row=0;
        for(NSString *action in @[@"pin",@"track",@"wander"]){
            NSMenuItem *item=commandIn(menu,action);
            if(!item)continue;
            WheelButton *b=[WheelButton buttonWithTitle:[item.title componentsSeparatedByString:@"    "].firstObject target:self action:@selector(activate:)];
            b.wantsLayer=YES;b.tag=_rows.count;b.row=item;b.bordered=NO;
            b.frame=NSMakeRect(10,y-82-42*row++,410,44);b.accessibilityLabel=b.title;
            [body addSubview:b];[_rows addObject:b];
        }

        menuText(body,tr(@"Size"),NSMakeRect(23,y-201,115,23),largeType?16:14,0);
        CharmSlider *zoom=[CharmSlider sliderWithValue:[menuStats[@"zoom"] integerValue] minValue:40 maxValue:115 target:self action:@selector(inlineChange:)];
        zoom.frame=NSMakeRect(144,y-201,204,24);zoom.identifier=@"size";zoom.continuous=NO;
        zoom.accessibilityLabel=tr(@"Size");[body addSubview:zoom];
        menuText(body,[NSString stringWithFormat:@"%ld%%",(long)zoom.integerValue],NSMakeRect(358,y-201,68,23),14,0);
    }
    if(!sound){y-=224;menuBlock(body,y-153,153);}
    CGFloat font=largeType?17:14.85;
    if(!sound)menuText(body,tr(@"General settings"),NSMakeRect(22,y-43,330,25),19.3,1.15);
    if(sound){
        menuBlock(body,y-242,242);
        menuText(body,tr(@"Audio"),NSMakeRect(22,y-43,320,25),19.3,1.15);
    }
    for(int i=0;i<2 && !sound;i++){
        NSString *key=i?@"Language":@"Quality";
        NSMenuItem *item=menuSource(menu,key);
        if(!item)continue;
        CGFloat x=i?223:25;
        menuText(body,tr(i?key:@"Graphics"),NSMakeRect(x-2,y-66,145,22),font,.85);
        WheelButton *choice=[WheelButton buttonWithTitle:item.title target:self action:@selector(activate:)];
        choice.row=item;choice.tag=_rows.count;choice.bordered=NO;choice.compact=YES;
        choice.frame=NSMakeRect(x,y-103,181,35);choice.accessibilityLabel=item.title;
        [body addSubview:choice];[_rows addObject:choice];
    }
    if(sound){
        NSArray *levels=@[@"fx:voice",@"fx:effect",@"fx:menu",@"ttsVolume"];
        NSArray *names=@[@"Voice volume",@"Effect volume",@"Menu volume",@"TTS volume"];
        for(int i=0;i<4;i++){
            CGFloat base=y-87-46*i;
            menuText(body,tr(names[i]),NSMakeRect(23,base,135,22),font,.35);
            NSInteger value=[menuStats[[levels[i] componentsSeparatedByString:@":"].lastObject] integerValue];
            CharmSlider *s=[CharmSlider sliderWithValue:value minValue:0 maxValue:100 target:self action:@selector(inlineChange:)];
            s.frame=NSMakeRect(160,base-1,188,24);s.continuous=NO;s.identifier=levels[i];
            s.toolTip=[NSString stringWithFormat:@"%ld%%",(long)value];
            menuText(body,s.toolTip,NSMakeRect(360,base,58,22),14,0);
            s.accessibilityLabel=tr(names[i]);[body addSubview:s];
        }
        return;
    }
    NSMenuItem *option=commandIn(menu,@"large");
    menuText(body,option.title,NSMakeRect(23,y-138,300,23),font,.35);
    CharmToggle *check=[CharmToggle checkboxWithTitle:@"" target:self action:@selector(tool:)];
    check.frame=NSMakeRect(352,y-141,42,28);check.identifier=@"large";check.state=option.state;
    check.accessibilityLabel=option.title;[body addSubview:check];
}


-(void)danceOptions:(id)sender{_options=YES;[self render:NO];}
-(void)importDance:(id)sender{
    NSMenuItem *item=commandIn(menu,@"vrma:Dance");
    if(item){dispatch_block_t restore=[self bookmark];[self dismiss:nil];[drop choose:item cancelled:restore];}
}
-(void)addMoreTiles:(NSMutableArray *)items body:(NSView *)body {
    // Fixed positions keep the same target under the pointer when state changes.
    NSArray *sections=@[@"Character & motion",@"Interaction & desktop"];
    NSArray *tiles=@[
        @[@"Character settings…    K",@"Daily behavior",@8,menuStats[@"personality"]?:@""],
        @[@"Wardrobe",@"Wardrobe",@3,tr(@"Outfits")],
        @[@"Manage motions…    P",@"Motion library",@16,[NSString stringWithFormat:@"%@ VRMA",menuStats[@"motionCount"]?:@0]],
        @[@"Motions",@"Motion settings",@7,tr(@"Timing")],
        @[@"Dance settings",@"Dance settings",@5,tr(commandIn(menu,@"dance:listen").state?@"On":@"Off")],
        @[@"Prop settings",@"Prop settings",@13,menuStats[@"propName"]?:tr(@"Import GLB…")],
        @[@"Desktop",@"Window & seat",@11,[self summaryForItem:menuSource(menu,@"Snap to window")]?:@""],
        @[@"Performance",@"Performance",@15,[NSString stringWithFormat:@"%@ fps",menuStats[@"fps"]]]
    ];
    for(NSInteger i=0;i<tiles.count;i++){
        NSArray *spec=tiles[i];
        CGFloat top=NSHeight(body.bounds)-226*(i/4);
        if(i%4==0)menuText(body,tr(sections[i/4]),NSMakeRect(7,top-33,416,27),19,.7);
        GardenItem *target=nil;
        for(GardenItem *item in items)if([item.identifier isEqual:spec[0]]){target=item;break;}
        if(!target)continue;
        [items removeObject:target];
        SettingsTile *tile=[SettingsTile buttonWithTitle:tr(spec[1]) target:self action:@selector(activate:)];
        tile.frame=NSMakeRect((i%2)*219,top-122-86*((i%4)/2),211,80);
        tile.symbol=[spec[2] integerValue];tile.summary=spec[3];tile.row=target;
        tile.bordered=NO;tile.wantsLayer=YES;tile.tag=_rows.count;
        tile.accessibilityLabel=tile.title;tile.accessibilityValue=tile.summary;
        tile.toolTip=[NSString stringWithFormat:@"%@ · %@",tile.title,tile.summary];
        [body addSubview:tile];[_rows addObject:tile];
    }
}
#include "WindowList.h"
#include "LibraryLayout.h"
-(void)layoutSheet:(CGFloat)height {
    [_sheet setFrameSize:NSMakeSize(482,height)];
    [_heading setFrame:NSMakeRect(52,height-56,295,34)];
    for(NSButton *b in _navigation)[b setFrameOrigin:NSMakePoint(NSMinX(b.frame),height-53)];
    [_tabs setFrameOrigin:NSMakePoint(28,height-135)];
    [self place:NO];
    _sheet.needsDisplay=YES;
}
-(void)render:(BOOL)refresh {
    if(_section<0 || _sheet.hidden)return;
    BOOL back=_returning;_returning=NO;
    _player.hidden=_section!=5 || _options;
    if(!_player.hidden){
        [self layoutSheet:705];[_player sync];
        _cursor=-1;_rows=[NSMutableArray new];return;
    }
    if(!refresh && canAnimate()){
        CATransition *slide=[CATransition animation];slide.type=kCATransitionFade;
        slide.duration=.16;slide.timingFunction=[CAMediaTimingFunction functionWithName:kCAMediaTimingFunctionEaseOut];
        CABasicAnimation *nudge=[CABasicAnimation animationWithKeyPath:@"transform.translation.x"];
        nudge.fromValue=back?@(-9):@9;nudge.toValue=@0;nudge.duration=.18;
        nudge.timingFunction=slide.timingFunction;
        [_scroll.layer addAnimation:nudge forKey:@"navigation"];
        [_scroll.layer addAnimation:slide forKey:@"page"];
    }
    CGFloat offset=refresh?_scroll.contentView.bounds.origin.y:CGFLOAT_MAX;
    if(_section==0 && [_path.lastObject isEqual:@"petWindows"]){[self drawWindows:offset];return;}
    NSArray *items=[self entries];
    ((MenuSurface *)_sheet).symbol=[@[@10,@1,@2,@3,@5,@5,@11,@7][_section] integerValue];
    _sheet.needsDisplay=YES;
    _heading.stringValue=tr(_section==0?@"Switch character":_returnTab==4 && _section==6?@"Window & seat":
                            _returnTab==4 && _section==4?@"Motion settings":sectionTitles()[_section]);
    NSString *parent=nil;
    for(NSString *key in _path.copy){
        NSMenuItem *found=nil;
        // Settings also contains localized section headings. Only menu items
        // can carry a submenu identifier when Unity refreshes the command tree.
        for(id entry in items){
            if(![entry isKindOfClass:NSMenuItem.class])continue;
            NSMenuItem *item=entry;
            if(item.submenu && [(item.representedObject?:item.identifier?:item.title) isEqual:key]){found=item;break;}
        }
        if(!found){[_path removeAllObjects];[self render:NO];return;}
        parent=_heading.stringValue;_heading.stringValue=found.title;items=found.submenu.itemArray;
    }
    if(!parent && _returnTab==4)parent=tr(@"More");
    if(_section==7 && _path.count==1 && _tabs.selectedSegment==4)parent=tr(@"More");
    NSString *title=_heading.stringValue;
    if(parent.length && parent.length+title.length<26)title=[NSString stringWithFormat:@"%@  ›  %@",parent,title];
    _heading.toolTip=title;
    _heading.attributedStringValue=panelString(title,largeType?23:21,.6,292,gold());
    BOOL home=_section==7 && !_path.count && menuStats[@"fps"];
    _stats.hidden=YES;

    _tabs.hidden=!home;

    if(home){
        NSMutableArray *rest=items.mutableCopy;
        for(id entry in items){
            if([entry isKindOfClass:NSString.class] && [entry isEqual:tr(@"General settings")])[rest removeObject:entry];
            if([entry isKindOfClass:NSMenuItem.class] && ![(GardenItem *)entry literal] && [@[@"Language",@"Quality",@"Large text"] containsObject:[entry identifier]])[rest removeObject:entry];
        }
        items=rest;
    }
    _stats.attributedStringValue=panelString(menuStats[@"format"]?[NSString stringWithFormat:@"Polys: %@      %@\nFPS: %@          MoeMate",menuStats[@"triangles"],menuStats[@"format"],menuStats[@"fps"]]:@"",10.2,.5,195,ivory());
    if(home)_heading.toolTip=_stats.stringValue;
    BOOL more=home && _tabs.selectedSegment==4;
    BOOL performance=_section==7 && [_path.lastObject isEqual:@"Performance"];
    BOOL library=_section==0 && !_path.count && menuStats[@"portraits"];
    BOOL confirm=_section==0 && [_path.lastObject hasPrefix:@"profile:"];
    if(confirm)_heading.attributedStringValue=panelString(tr(@"Remove from library"),largeType?23:21,.6,292,gold());
    CGFloat height=confirm?326:library?([(NSDictionary *)menuStats[@"portraits"] count]<=1?442:646):home?705:performance?250:MIN(705,MAX(206,118+44*items.count));
    [self layoutSheet:height];
    _scroll.frame=NSMakeRect(26,24,456,height-(home?172:118));
    NSInteger space=home?(_tabs.selectedSegment==0?385:_tabs.selectedSegment==1?252:0):0;
    NSView *body=[NSView new];
    _rows=[NSMutableArray new];
    if(library){
        [self drawLibrary:body items:items offset:offset refresh:refresh];
        return;
    }
    if(more){
        body.frame=NSMakeRect(0,0,430,NSHeight(_scroll.bounds));
        NSMutableArray *remaining=items.mutableCopy;
        [self addMoreTiles:remaining body:body];
        items=remaining;space=440;
    }
    if(confirm)space=112;
    CGFloat required=space+items.count*44-(performance?88:0);
    CGFloat total=MAX(NSHeight(_scroll.bounds),required);
    if(more && total>NSHeight(body.bounds)){
        for(NSView *view in body.subviews)[view setFrameOrigin:NSMakePoint(NSMinX(view.frame),NSMinY(view.frame)+total-NSHeight(body.bounds))];
    }
    body.frame=NSMakeRect(0,0,430,total);
    CGFloat y=NSHeight(body.bounds);NSInteger previous=_cursor;
    _cursor=-1;
    if(more){y-=space;_cursor=_rows.count?0:-1;}
    else if(confirm){
        NSString *key=[_path.lastObject stringByReplacingOccurrencesOfString:@"profile:" withString:@"select:"];
        NSString *file=menuStats[@"portraits"][key][@"file"];
        AvatarMedallion *portrait=[[AvatarMedallion alloc] initWithFrame:NSMakeRect(19,y-97,82,82)];
        [body addSubview:portrait];[portrait load:key path:file];
        menuText(body,commandIn(menu,key).title?:file.lastPathComponent,NSMakeRect(118,y-54,295,27),19,.4);
        menuText(body,file.lastPathComponent,NSMakeRect(118,y-81,295,22),14,.2);
        y-=space;
    }
    else if(space){[self mainControls:body top:y];y-=space;if(_rows.count)_cursor=0;}
    if(home && _tabs.selectedSegment==3)[self drawSlots:body top:y];
    CGFloat blockStart=y;
    for(id node in items){
        if([node isKindOfClass:NSString.class]){
            if(y<blockStart)menuBlock(body,y+3,blockStart-y-5);
            blockStart=y;
            y-=44;
            NSTextField *header=[NSTextField labelWithString:[node uppercaseString]];
            header.frame=NSMakeRect(22,y+3,370,25);header.textColor=plum();
            header.attributedStringValue=panelString([@"✦  " stringByAppendingString:header.stringValue],largeType?18:16,.7,360,accent());
            [body addSubview:header];continue;
        }
        GardenItem *item=node;
        if(item.separatorItem)continue;
        NSArray *parts=item.literal?@[item.title]:[item.title componentsSeparatedByString:@"    "];
        BOOL rate=performance && [item.representedObject hasPrefix:@"fps:"];
        BOOL profile=[item.representedObject hasPrefix:@"profile:"];
        BOOL remove=[item.representedObject hasPrefix:@"remove:"];
        Class type=rate?FrameChoice.class:profile || remove?LibraryProfile.class:WheelButton.class;
        WheelButton *b=[type buttonWithTitle:parts.firstObject target:self action:@selector(activate:)];
        b.wantsLayer=YES;b.row=item;b.tag=_rows.count;b.bordered=NO;b.toolTip=item.title;b.accessibilityLabel=item.title;
        b.enabled=item.representedObject!=nil || item.submenu!=nil;
        if([menuStats[@"following"] boolValue] && [item.representedObject hasPrefix:@"dance:"] &&
           ![@[@"dance:sync",@"dance:stop"] containsObject:item.representedObject])b.enabled=NO;
        b.summary=[self summaryForItem:item];
        if(b.summary.length)b.accessibilityValue=b.summary;
        if(parts.count>1)b.shortcut=parts.lastObject;
        if(rate){
            if(_rows.count==1)y-=44;
            b.frame=NSMakeRect(17+132*(_rows.count-1),y,132,40);
            b.accessibilityValue=@(item.state==NSControlStateValueOn);
        }else{y-=44;b.frame=NSMakeRect(10,y,410,44);}
        if(profile){
            NSString *key=[item.representedObject stringByReplacingOccurrencesOfString:@"profile:" withString:@"select:"];
            AvatarMedallion *portrait=[[AvatarMedallion alloc] initWithFrame:NSMakeRect(9,3,38,38)];
            [b addSubview:portrait];[portrait load:key path:menuStats[@"portraits"][key][@"file"]];
        }
        if(b.enabled && (_cursor<0 || (refresh && b.tag==previous)))_cursor=b.tag;
        [body addSubview:b];[_rows addObject:b];
    }
    if(blockStart>y)menuBlock(body,y,blockStart-y-2);
    if(home && back && _sourceRow>=0 && _sourceRow<_rows.count){
        _cursor=_sourceRow;_rows[_cursor].selected=YES;
    }else if(more && refresh && previous>=0 && previous<_rows.count)_cursor=previous;
    if(_cursor>=0 && !home && refresh)_rows[_cursor].selected=YES;
    if(!refresh && _path.count){
        for(WheelButton *choice in _rows)if(choice.enabled && choice.row.state==NSControlStateValueOn){
            _cursor=choice.tag;choice.selected=YES;break;
        }
    }
    _scroll.documentView=body;
    [body scrollPoint:NSMakePoint(0,MIN(offset,MAX(0,NSHeight(body.bounds)-NSHeight(_scroll.contentView.bounds))))];
}
-(BOOL)key:(NSEvent *)e {
    NSInteger k=e.keyCode;
    if(k==122 || [@[@"m",@"q"] containsObject:e.charactersIgnoringModifiers.lowercaseString?:@""]){[self shrink];return YES;}
    if(_section==7 && !_tabs.hidden && _tabs.selectedSegment==4 && _cursor>=0 && k>=123 && k<=126){
        NSInteger i=_cursor;
        if(k==124 && i%2==0)i++;
        if(k==123 && i%2==1)i--;
        if(k==125)i=i>=8?i+1:MIN(i+2,8);
        if(k==126)i=i>8?i-1:i-2;
        if(i>=0 && i<_rows.count && _rows[i].enabled){
            [self hover:_rows[i]];[_rows[i] scrollRectToVisible:_rows[i].bounds];
        }
        return YES;
    }
    if(_section==0 && !_path.count && [menuStats[@"busy"] boolValue] && _cursor<0 && (k==36 || k==76 || k==49))return YES;
    if(_section==0 && menuStats[@"portraits"] && !_path.count && _cursor>=0 && _cursor<_rows.count && k>=123 && k<=126){
        NSInteger i=_cursor;
        if(k==123 && i>0)i--;
        if(k==124 && i+1<_rows.count)i++;
        NSInteger first=petNumber?3:4;
        if(k==125)i=i<first?first+MIN(i,1):i+2;
        if(k==126)i=i<first?i:i<first+2?i-first:i-2;
        NSInteger stride=k==123?-1:k==124?1:k==125?2:-2;
        while(i>=0 && i<_rows.count && !_rows[i].enabled)i+=stride;
        if(i>=0 && i<_rows.count){
            [self hover:_rows[i]];[_rows[i] scrollRectToVisible:_rows[i].bounds];
        }
        return YES;
    }
    if((k==123 || k==124) && _cursor>=0 && _cursor<_rows.count && [_rows[_cursor] isKindOfClass:FrameChoice.class]){
        NSInteger next=_cursor+(k==123?-1:1);
        if(next>=0 && next<_rows.count && [_rows[next] isKindOfClass:FrameChoice.class])[self hover:_rows[next]];
        return YES;
    }
    if(k==53 || k==51 || (k==123 && _section>=0)){
        if(_section<0)[self shrink];else [self back:nil];return YES;
    }
    BOOL accept=k==36 || k==76 || k==49;
    NSInteger dir=(k==123 || k==126 || (e.modifierFlags&NSEventModifierFlagShift))?-1:1;
    BOOL move=k==48 || (k>=123 && k<=126);
    if(_section>=0){
        if(!_tabs.hidden && _tabs.selectedSegment==3 && k!=48){
            NSArray *tiles=_scroll.documentView.subviews;
            if(tiles.count==9 && move){
                _cursor=_cursor<0?0:(_cursor+dir*((k==125 || k==126)?3:1)+8)%8;
                for(NSView *v in tiles)if([v isKindOfClass:SlotTile.class]){
                    v.wantsLayer=YES;v.layer.cornerRadius=12;
                    v.layer.borderColor=jade().CGColor;v.layer.borderWidth=v.tag==_cursor?2:0;
                }
            }else if(accept && _cursor>=0 && _cursor<8 && tiles.count==9)[self swap:tiles[_cursor+1]];
            return YES;
        }
        if(!_tabs.hidden && k==48){
            _tabs.selectedSegment=(_tabs.selectedSegment+dir+_tabs.segmentCount)%_tabs.segmentCount;[self selectTab:nil];return YES;
        }
        if(_cursor>=0 && _cursor<_rows.count && (accept || (k==124 && (_rows[_cursor].row.submenu || [_rows[_cursor].row.representedObject hasSuffix:@"Page"]))))[self activate:_rows[_cursor]];
        else if(move && _cursor>=0){
            NSInteger count=_rows.count,i=_cursor;
            do{i=(i+dir+count)%count;}while(!_rows[i].enabled);
            [self hover:_rows[i]];[_rows[i] scrollRectToVisible:_rows[i].bounds];
        }
    }else{
        NSInteger digit=e.charactersIgnoringModifiers.integerValue;
        if(digit>=1 && digit<=8)[self openSection:digit-1];
        else if(accept && _index>=0)[_buttons[_index] performClick:nil];
        else if(move){NSInteger count=_buttons.count;_index=_index<0?(dir>0?0:count-1):(_index+dir+count)%count;[self mark];}
    }
    return YES;
}
-(instancetype)init {
    if(!(self=[super init]))return nil;
    _section=-1;_path=[NSMutableArray new];
    _window=[[PetalWindow alloc] initWithContentRect:NSMakeRect(0,0,300,300) styleMask:NSWindowStyleMaskBorderless backing:NSBackingStoreBuffered defer:NO];
    _window.animationBehavior=NSWindowAnimationBehaviorNone;
    _window.acceptsMouseMovedEvents=YES;_window.contentView.wantsLayer=YES;
    _window.appearance=[NSAppearance appearanceNamed:NSAppearanceNameAqua];
    _window.opaque=NO;_window.backgroundColor=NSColor.clearColor;_window.level=NSFloatingWindowLevel+3;
    _window.hidesOnDeactivate=YES;_window.releasedWhenClosed=NO;_window.hasShadow=YES;
    _garden=[[RingFace alloc] initWithFrame:NSMakeRect(0,0,300,300)];_garden.wantsLayer=YES;[_window.contentView addSubview:_garden];
    _sheet=[[MenuSurface alloc] initWithFrame:NSMakeRect(0,0,482,705)];[_window.contentView addSubview:_sheet];
    _sheet.wantsLayer=YES;_sheet.layer.cornerRadius=17;_sheet.layer.masksToBounds=YES;
    _heading=[NSTextField labelWithString:@""];_heading.frame=NSMakeRect(51,649,151,32);
    _heading.lineBreakMode=NSLineBreakByTruncatingMiddle;_heading.textColor=gold();[_sheet addSubview:_heading];
    _stats=[NSTextField labelWithString:@""];_stats.frame=NSMakeRect(275,637,196,37);_stats.textColor=ivory();
    _stats.font=panelFont(10.2);_stats.maximumNumberOfLines=2;[_sheet addSubview:_stats];
    _navigation=[NSMutableArray new];
    for(int i=0;i<3;i++){
        NSButton *nav=[NSButton buttonWithTitle:@"" target:self action:i==0?@selector(back:):i==1?@selector(help:):@selector(dismiss:)];
        nav.image=[NSImage imageWithSystemSymbolName:@[@"chevron.left",@"questionmark.circle",@"xmark.circle"][i] accessibilityDescription:nil];
        nav.image=[nav.image imageWithSymbolConfiguration:[NSImageSymbolConfiguration configurationWithPointSize:23 weight:NSFontWeightMedium]];
        nav.bordered=NO;nav.frame=NSMakeRect(361+i*35,652,32,32);nav.contentTintColor=ivory();
        nav.accessibilityLabel=tr(@[@"Back",@"Quick start",@"Close"][i]);nav.toolTip=nav.accessibilityLabel;[_sheet addSubview:nav];
        [_navigation addObject:nav];
    }
    _scroll=[[NSScrollView alloc] initWithFrame:NSMakeRect(26,106,456,482)];_scroll.wantsLayer=YES;_scroll.scrollerStyle=NSScrollerStyleOverlay;_scroll.autohidesScrollers=YES;_scroll.hasVerticalScroller=YES;_scroll.drawsBackground=NO;
    _tabs=[CharmTabs segmentedControlWithLabels:@[tr(@"General"),tr(@"Audio"),tr(@"Chat"),tr(@"Wheel"),tr(@"More")] trackingMode:NSSegmentSwitchTrackingSelectOne target:self action:@selector(selectTab:)];
    _tabs.frame=NSMakeRect(28,570,426,36);_tabs.hidden=YES;[_sheet addSubview:_tabs];
    _scroll.verticalScroller=[PanelScroller new];[_sheet addSubview:_scroll];_sheet.hidden=YES;
    _player=[[DanceSurface alloc] initWithMenu:self];_player.hidden=YES;_player.wantsLayer=YES;[_sheet addSubview:_player];return self;
}
-(void)help:(id)sender{[self launchPanel:@"guide"];}
@end
static QuickPanel *wheel;
static void showWheel(void) {
    if(stageMode==2){queue(@"compact");return;}
    if(dragging || modal)return;
    if(wheel.window.visible){[wheel shrink];return;}
    eventSounds|=1;
    if(!wheel)wheel=[QuickPanel new];
    [drop menuWillOpen:menu];wheel.frontRule=appRule.hidden?nil:appRule;[drop menuDidClose:menu];
    wheel.options=NO;wheel.returnTab=-1;[wheel.path removeAllObjects];[wheel back:nil];
    [NSApp activateIgnoringOtherApps:YES];[wheel.window makeKeyAndOrderFront:nil];

    if([NSProcessInfo.processInfo.arguments containsObject:@"garden"] && [NSProcessInfo.processInfo.arguments containsObject:@"-desktopTrace"])
        NSLog(@"RadialOpened %ld",(long)wheel.window.windowNumber);
}
