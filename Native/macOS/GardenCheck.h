static void gardenBack(NSPanel *panel){
    PetalPanel *sheet=(PetalPanel *)panel;
    if(!sheet.visible || !sheet.returnAction || sheet.backButton.hidden || !sheet.backButton ||
       NSIntersectsRect(sheet.backButton.frame,sheet.closeButton.frame) ||
       !NSContainsRect(sheet.contentView.bounds,sheet.backButton.frame))
        NSLog(@"Garden failure missing back %@",sheet.title);
    [sheet.backButton performClick:nil];
}
static void gardenButton(NSPanel *panel,NSString *command){
    for(NSView *v in panel.contentView.subviews)if([v.identifier isEqual:command]){
        [(NSButton *)v performClick:nil];return;
    }
    NSLog(@"Garden failure button %@",command);
}
// Opt-in, app-local test. No global keys, network, external window capture or persistent profile.
static void checkShortcut(NSInteger index){
    NSRect r=pet.frame;
    updateBar(NSMakePoint(NSMinX(r)-5,NSMidY(r)));
    updateBar(NSMakePoint(NSMidX(r),NSMidY(r)));
    if(!shortcuts.visible){NSLog(@"Garden failure missing shortcut %ld",(long)index);return;}
    SweetAction *b=shortcuts.contentView.subviews[index];
    [b performClick:nil];
    NSLog(@"Garden action %@",b.identifier);
}
static void clickRing(NSInteger tag){
    WheelButton *button=(WheelButton *)[wheel.garden viewWithTag:tag];
    if(!button || !button.count){NSLog(@"Garden failure missing segment %ld",(long)tag);return;}
    CGFloat angle=(button.slot+.5)*2*M_PI/button.count;
    CGFloat diameter=NSWidth(wheel.window.frame);
    NSPoint pt=NSMakePoint(diameter*(.5+.4*sin(angle)),diameter*(.5+.4*cos(angle)));
    NSView *target=[wheel.window.contentView hitTest:pt];
    if(target!=button){NSLog(@"Garden failure sector %ld",(long)tag);return;}
    [(NSButton *)target performClick:nil];
}
#include "LibraryCheck.h"
#include "WindowCheck.h"
#include "ClockCheck.h"
#include "RoleCheck.h"
#include "HomeCheck.h"
#include "PackCheck.h"
#include "DanceCheck.h"
#include "RigCheck.h"
static void checkGarden(void){
    NSArray *args=NSProcessInfo.processInfo.arguments;
    if(![args containsObject:@"-desktopTrace"] || ![args containsObject:@"garden"])return;
    if([args containsObject:@"-rigTest"] && [argumentAfter(@"-instance") hasPrefix:@"p20_"]){checkRigMenu();return;}
    if([args containsObject:@"-danceTest"] && [argumentAfter(@"-instance") hasPrefix:@"p11_"]){checkDanceLink([args containsObject:@"-audioRulesTest"]);return;}
    if([args containsObject:@"-packCheck"] && ([argumentAfter(@"-instance") hasPrefix:@"p14_"] || [argumentAfter(@"-instance") hasPrefix:@"p15_"])){checkPacks();return;}
    if(argumentAfter(@"-homeTest") && [argumentAfter(@"-instance") hasPrefix:@"p13_"]){checkHome(argumentAfter(@"-homeTest"));return;}
    if([args containsObject:@"-roleTest"] && [argumentAfter(@"-instance") hasPrefix:@"p12_"]){checkRole([args containsObject:@"-restoreRole"]);return;}
    if([args containsObject:@"-clockTest"]){checkClocks();return;}
    if([args containsObject:@"-windowTest"]){checkWindows();return;}
    if([args containsObject:@"-libraryTest"]){checkLibrary(args);return;}
    __block NSInteger step=0;
    __block int retries=0;
    NSRect screen=pet.screen.visibleFrame;
    NSPoint left=NSMakePoint(NSMinX(screen)+18,NSMinY(screen)+20);
    NSPoint right=NSMakePoint(NSMaxX(screen)-NSWidth(pet.frame)-18,NSMaxY(screen)-NSHeight(pet.frame)-20);
    [NSTimer scheduledTimerWithTimeInterval:1.6 repeats:YES block:^(NSTimer *timer){
        if(!pet){[timer invalidate];return;}
        NSWindow *w=nil;NSString *label=nil;
        if(step==41 && ![args containsObject:@"-starCheck"])step=45;
        if(step>=42 && step<=45 && [args containsObject:@"-starCheck"] && !wheel.window.visible){
            NSLog(@"Garden reopening dismissed settings at step %ld",(long)step);
            showWheel();clickRing(7);
            if(step>=44){wheel.tabs.selectedSegment=3;[wheel selectTab:nil];}
        }
        switch(step++){
            case 0:{
                NSPoint pt=NSMakePoint(NSWidth(pet.frame)*.5,NSHeight(pet.frame)*.47);
                [NSApp postEvent:[NSEvent mouseEventWithType:NSEventTypeRightMouseDown location:pt modifierFlags:0 timestamp:NSProcessInfo.processInfo.systemUptime windowNumber:pet.windowNumber context:nil eventNumber:0 clickCount:1 pressure:1] atStart:NO];
                return;
            }
            case 1:
                if(!wheel.window.visible && retries++<2){step=0;NSLog(@"Garden retry right click");return;}
                w=wheel.window;label=@"wheel";break;
            case 2:case 3:case 4:case 5:case 6:case 7:case 8:{
                int index=(int)step-1;if(index==8)index=0;
                // Focus changes dismiss the popover. Reopen before testing the next section.
                if(!wheel.window.visible)showWheel();
                if(wheel.section>=0)[wheel back:nil];
                NSButton *segment=(NSButton *)[wheel.garden viewWithTag:index];
                if(index>0 && segment)clickRing(index);
                else [wheel openSection:index];
                if(index==7){
                    wheel.tabs.selectedSegment=1;[wheel selectTab:nil];
                    NSInteger levels=0;
                    for(NSControl *v in [wheel.scroll.documentView subviews])if([v isKindOfClass:NSSlider.class] && [v.identifier hasPrefix:@"fx:"])levels++;
                    if(levels!=3)NSLog(@"Garden failure missing volume levels");
                    wheel.tabs.selectedSegment=0;[wheel selectTab:nil];
                    if([args containsObject:@"-starCheck"])step=107;
                }
                w=wheel.window;label=[NSString stringWithFormat:@"group%d",index];
                break;
            }
            case 107:{
                if(!wheel.window.visible){showWheel();clickRing(7);}
                for(WheelButton *b in wheel.rows)if([b.row.identifier isEqual:@"Quality"]){[b performClick:nil];break;}
                if(wheel.path.count!=1)NSLog(@"Garden failure open quality");
                for(WheelButton *b in wheel.rows)if([b.row.representedObject isEqual:@"light:preset:1"]){
                    [b performClick:nil];break;
                }
                return;
            }
            case 108:{
                if(!wheel.window.visible || ![wheel.path.lastObject isEqual:@"Quality"] ||
                   commandIn(menu,@"light:preset:1").state!=NSControlStateValueOn)
                    NSLog(@"Garden failure quality refresh");
                if(wheel.cursor<0 || wheel.cursor>=wheel.rows.count || ![wheel.rows[wheel.cursor].row.representedObject isEqual:@"light:preset:1"])
                    NSLog(@"Garden failure quality selection focus");
                w=wheel.window;label=@"quality";break;
            }
            case 109:
                [wheel back:nil];
                if(wheel.path.count || wheel.tabs.hidden)NSLog(@"Garden failure quality back");
                for(WheelButton *b in wheel.rows)if([b.row.representedObject isEqual:@"characterPage"]){[b performClick:nil];break;}
                if(wheel.section!=0 || !commandIn(menu,@"import"))NSLog(@"Garden failure library entry");
                [wheel back:nil];
                if(wheel.section!=7 || wheel.tabs.selectedSegment!=0)NSLog(@"Garden failure library return");
                step=8;return;
            case 9:
                if(!wheel.window.visible){showWheel();[wheel openSection:0];}
                for(WheelButton *row in wheel.rows)if([row.row.representedObject isEqual:@"character"]){[row performClick:nil];break;}
                return;
            case 10:w=character.panel;label=@"character";break;
            case 11:
                [character.panel close];
                if([args containsObject:@"-starCheck"])checkShortcut(0);
                else{if(!wheel.window.visible)showWheel();clickRing(1);}
                return;
            case 12:w=chatPanel.panel;label=@"empty";
                if((chatPanel.panel.returnAction!=nil)==[args containsObject:@"-starCheck"])
                    NSLog(@"Garden failure chat back does not match launch source");
                dispatch_after(dispatch_time(DISPATCH_TIME_NOW,650*NSEC_PER_MSEC),dispatch_get_main_queue(),^{queue(@"gardenLines");});
                break;
            case 13:w=chatPanel.panel;label=@"chat";break;
            case 14:
                if(dialogueSettings || !chatPanel.panel.visible)NSLog(@"Garden failure mixed chat");
                chatPanel.input.stringValue=@"draft test";
                showWheel();clickRing(7);wheel.tabs.selectedSegment=2;[wheel selectTab:nil];
                for(WheelButton *row in wheel.rows)if([row.row.representedObject isEqual:@"chatSettings"]){[row performClick:nil];break;}
                return;
            case 15:{
                NSTextField *field=dialogueSettings.fields[@"model"];
                [dialogueSettings.panel makeFirstResponder:field];
                [field selectText:nil];
                if(!field.currentEditor || ![field.superview isKindOfClass:StarField.class])NSLog(@"Garden failure editor focus");
                if(chatPanel.panel.visible || dialogueSettings.tabs.segmentCount!=3)NSLog(@"Garden failure mixed settings");
                w=dialogueSettings.panel;label=@"connection";
                if([args containsObject:@"-starCheck"])step=115;
                break;}
            case 115:
                if(![[(StarField *)[dialogueSettings.fields[@"model"] superview] active].selectedTextAttributes[NSBackgroundColorAttributeName] isEqual:gold()])
                    NSLog(@"Garden failure field selection");
                [dialogueSettings.more performClick:nil];
                if(dialogueSettings.labels[@"history"].hidden)NSLog(@"Garden failure advanced connection");
                w=dialogueSettings.panel;label=@"connectionAdvanced";step=16;break;
            case 16:{
                StarField *host=(StarField *)[dialogueSettings.fields[@"model"] superview];
                if(![args containsObject:@"-starCheck"] && (!host.active || ![host.active.selectedTextAttributes[NSBackgroundColorAttributeName] isEqual:gold()]))
                    NSLog(@"Garden failure field selection");
                dialogueSettings.tabs.selectedSegment=1;[dialogueSettings tab:nil];w=dialogueSettings.panel;label=@"speech";
                if([args containsObject:@"-starCheck"])step=116;
                break;}
            case 116:case 117:{
                NSPopUpButton *voice=dialogueSettings.fields[@"voice"];
                [voice selectItemAtIndex:step-116];[voice sendAction:voice.action to:voice.target];
                if(step==118)[dialogueSettings.more performClick:nil];
                w=dialogueSettings.panel;label=step==117?@"speechMac":@"speechAdvanced";break;}
            case 118:
                [dialogueSettings.fields[@"voice"] selectItemAtIndex:0];[dialogueSettings layoutFields];step=17;return;
            case 17:dialogueSettings.tabs.selectedSegment=2;[dialogueSettings tab:nil];w=dialogueSettings.panel;label=@"events";break;
            case 18:{
                NSButton *save=[NSButton new];save.identifier=@"save";[dialogueSettings apply:save];return;
            }
            case 19:
                if(chatPanel.panel.visible || ![dialogueSettings.status.stringValue isEqual:tr(@"Saved")])NSLog(@"Garden failure save");
                if([args containsObject:@"-starCheck"]){
                    gardenBack(dialogueSettings.panel);
                    if(!wheel.window.visible || wheel.section!=7 || wheel.tabs.selectedSegment!=2)NSLog(@"Garden failure chat tab back");
                    [wheel dismiss:nil];
                }else [dialogueSettings.panel close];
                w=chatPanel.panel;label=@"restored";
                if(chatPanel.history.turns.count!=4 || ![chatPanel.input.stringValue isEqual:@"draft test"])NSLog(@"Garden failure lost input");
                break;
            case 20:[chatPanel.panel close];queue(@"studio");return;
            case 21:
                w=studio.panel;label=@"studio";
                if([args containsObject:@"-verifyDanceMenu"])step=121;
                break;
            case 121:
                [studio.table selectRowIndexes:[NSIndexSet indexSetWithIndex:1] byExtendingSelection:NO];
                if(studio.table.selectedRow!=1 || ![studio.caption.stringValue containsString:studio.rows[1][@"title"]])NSLog(@"Garden failure list selection");
                [studio.more performClick:nil];w=studio.panel;label=@"studioNext";step=22;break;
            case 22:[studio.panel close];queue(@"tuning");return;
            case 23:w=tuning.panel;label=@"tuning";break;
            case 24:[tuning.panel close];queue(@"editor");return;
            case 25:{
                NSInteger tiles=0;
                for(NSView *view in expressionPanel.contentView.subviews)if([view isKindOfClass:ExpressionTile.class]){
                    tiles++;if([view.identifier isEqual:@"smile"])[(NSButton *)view performClick:nil];
                }
                if(tiles!=3)NSLog(@"Garden failure expression tiles");
                w=expressionPanel;label=@"expressions";
                if([args containsObject:@"-starCheck"])step=125;
                break;
            }
            case 125:
                if(!controls.more.hidden)[controls.more performClick:nil];
                w=expressionPanel;label=@"allExpressions";step=26;break;
            case 26:[expressionPanel close];queue(@"reminders");return;
            case 27:w=reminders.panel;label=@"reminders";
                if([args containsObject:@"-starCheck"])step=127;
                break;
            case 127:
                [reminders.alarms.add performClick:nil];
                if(reminders.alarms.editor.hidden || !reminders.alarms.list.hidden)NSLog(@"Garden failure alarm editor");
                w=reminders.panel;label=@"alarmEdit";break;
            case 128:
                [reminders.alarms.minute selectItemAtIndex:37];[reminders.alarms.timerLink performClick:nil];return;
            case 129:
                w=reminders.timer;label=@"timerChild";break;
            case 130:
                gardenBack(reminders.timer);
                if(!reminders.panel.visible || reminders.alarms.editor.hidden || reminders.alarms.minute.indexOfSelectedItem!=37)
                    NSLog(@"Garden failure alarm draft");
                w=reminders.panel;label=@"alarmBack";step=28;break;
            case 28:[reminders.panel close];tutorial();w=guide;label=@"guide";break;
            case 29:[guide close];move(right);checkShortcut(0);return;
            case 30:
                if(chatPanel.panel.returnAction)NSLog(@"Garden failure shortcut stale back");
                if([args containsObject:@"-starCheck"])[chatPanel toggleHistory:nil];
                w=chatPanel.panel;label=@"chatLeft";break;
            case 31:move(left);return;
            case 32:w=chatPanel.panel;label=@"chatRight";break;
            case 33:[chatPanel.panel close];checkShortcut(1);return;
            case 34:queue(@"prop:None");return;
            case 35:checkShortcut(2);return;
            case 36:queue(@"prop:None");return;
            case 37:checkShortcut(3);return;
            case 38:checkShortcut(3);return;
            case 39:checkShortcut(4);return;
            case 40:w=reminders.timer;label=@"countdown";break;
            case 41:
                if([args containsObject:@"-starCheck"]){
                    [reminders.timer close];showWheel();clickRing(7);
                    wheel.tabs.selectedSegment=1;[wheel selectTab:nil];w=wheel.window;label=@"audioTab";break;
                }
                return;
            case 42:
                wheel.tabs.selectedSegment=2;[wheel selectTab:nil];w=wheel.window;label=@"chatTab";
                step=142;break;
            case 142:{
                wheel.tabs.selectedSegment=4;[wheel selectTab:nil];
                NSInteger tiles=0;
                for(WheelButton *row in wheel.rows)if([row isKindOfClass:SettingsTile.class])tiles++;
                if(tiles!=8)NSLog(@"Garden failure missing tiles %ld",(long)tiles);
                if(tiles==8){
                    for(NSInteger i=0;i<8;i++){
                        NSRect frame=wheel.rows[i].frame;
                        if(!NSContainsRect(wheel.scroll.documentVisibleRect,frame))NSLog(@"Garden failure clipped tile %ld",(long)i);
                        for(NSInteger j=0;j<i;j++)
                            if(NSIntersectsRect(frame,wheel.rows[j].frame))NSLog(@"Garden failure overlapping tiles");
                    }
                    wheel.cursor=0;
                    for(NSArray *pair in @[@[@124,@1],@[@125,@3],@[@123,@2],@[@126,@0]]){
                        NSEvent *key=[NSEvent keyEventWithType:NSEventTypeKeyDown location:NSZeroPoint modifierFlags:0
                            timestamp:NSProcessInfo.processInfo.systemUptime windowNumber:wheel.window.windowNumber context:nil
                            characters:@"" charactersIgnoringModifiers:@"" isARepeat:NO keyCode:[pair[0] unsignedShortValue]];
                        if(![wheel key:key] || wheel.cursor!=[pair[1] intValue])NSLog(@"Garden failure grid keys");
                    }
                }
                w=wheel.window;label=@"moreTab";break;}
            case 143:case 144:case 145:case 146:case 147:case 148:{
                NSInteger i=step-144;
                if(i)[wheel back:nil];
                if(wheel.tabs.selectedSegment!=4 || wheel.tabs.hidden || wheel.section!=7)
                    NSLog(@"Garden failure more return");
                NSString *key=@[@"Desktop",@"Motions",@"Wardrobe",@"Dance settings",@"Prop settings",@"Performance"][i];
                WheelButton *link=nil;
                for(WheelButton *row in wheel.rows)if([row.row.identifier isEqual:key])link=row;
                if(!link)NSLog(@"Garden failure no tile %@",key);
                [link performClick:nil];
                if(i<3 && wheel.section!=[@[@6,@4,@3][i] integerValue])NSLog(@"Garden failure section %@",key);
                if(i>=3 && ![wheel.path.lastObject isEqual:key])NSLog(@"Garden failure path %@",key);
                for(WheelButton *row in wheel.rows)
                    if([@[@"pin",@"track",@"wander",@"studio"] containsObject:row.row.representedObject?:@""])
                        NSLog(@"Garden failure duplicate command %@",row.row.representedObject);
                label=@[@"windows",@"motionOptions",@"outfits",@"danceOptions",@"props",@"performance"][i];w=wheel.window;
                break;}
            case 149:
                for(WheelButton *row in wheel.rows)if([row.row.representedObject isEqual:@"fps:30"]){[row performClick:nil];break;}
                return;
            case 150:
                if(commandIn(menu,@"fps:30").state!=NSControlStateValueOn || ![wheel.path.lastObject isEqual:@"Performance"])
                    NSLog(@"Garden failure fps refresh");
                [wheel back:nil];
                if(wheel.cursor!=7 || wheel.tabs.selectedSegment!=4)NSLog(@"Garden failure tile focus");
                w=wheel.window;label=@"moreUpdated";break;
            case 151:
                for(WheelButton *row in wheel.rows)if([row.row.representedObject isEqual:@"character"]){[row performClick:nil];break;}
                return;
            case 152:
                gardenButton(character.panel,@"studio");return;
            case 153:
                if(character.panel.visible)NSLog(@"Garden failure overlapping parent");
                w=studio.panel;label=@"nestedStudio";break;
            case 154:
                gardenBack(studio.panel);
                if(!character.panel.visible || ![(PetalPanel *)character.panel returnAction])NSLog(@"Garden failure nested back");
                w=character.panel;label=@"characterBack";break;
            case 155:
                gardenButton(character.panel,@"editor");return;
            case 156:
                gardenBack(expressionPanel);gardenButton(character.panel,@"tuning");return;
            case 157:
                gardenBack(tuning.panel);gardenBack(character.panel);
                if(!wheel.window.visible || wheel.section!=7 || wheel.tabs.selectedSegment!=4 || wheel.cursor!=0)
                    NSLog(@"Garden failure return to more");
                w=wheel.window;label=@"moreBack";break;
            case 158:
                for(WheelButton *row in wheel.rows)if([row.row.representedObject isEqual:@"studio"]){[row performClick:nil];break;}
                return;
            case 159:
                if(!studio.panel.visible)NSLog(@"Garden failure studio shortcut");
                [NSApp postEvent:[NSEvent keyEventWithType:NSEventTypeKeyDown location:NSZeroPoint modifierFlags:0
                    timestamp:NSProcessInfo.processInfo.systemUptime windowNumber:studio.panel.windowNumber context:nil
                    characters:@"\033" charactersIgnoringModifiers:@"\033" isARepeat:NO keyCode:53] atStart:NO];return;
            case 160:
                if(!wheel.window.visible || wheel.section!=7 || wheel.tabs.selectedSegment!=4 || studio.panel.visible)
                    NSLog(@"Garden failure escape return");
                for(WheelButton *row in wheel.rows)if([row.row.representedObject isEqual:@"wardrobePage"]){[row performClick:nil];break;}
                for(WheelButton *row in wheel.rows)if([row.row.identifier isEqual:@"Expressions"]){[row performClick:nil];break;}
                for(WheelButton *row in wheel.rows)if([row.row.representedObject isEqual:@"editor"]){[row performClick:nil];break;}
                return;
            case 161:
                gardenBack(expressionPanel);
                if(!wheel.window.visible || wheel.section!=3 || ![wheel.path.lastObject isEqual:@"Expressions"])
                    NSLog(@"Garden failure nested list return");
                w=wheel.window;label=@"listBack";break;
            case 162:
                [wheel.scroll.documentView scrollPoint:NSZeroPoint];
                [wheel help:nil];return;
            case 163:
                gardenBack(guide);
                if(!wheel.window.visible || wheel.section!=3 || ![wheel.path.lastObject isEqual:@"Expressions"] ||
                    fabs(wheel.scroll.contentView.bounds.origin.y)>1)NSLog(@"Garden failure guide scroll");
                w=wheel.window;label=@"guideBack";break;
            case 164:
                [wheel back:nil];[wheel back:nil];step=43;return;
            case 43:
                wheel.tabs.selectedSegment=3;[wheel selectTab:nil];w=wheel.window;label=@"wheelTab";break;
            case 44:{
                NSMutableArray *tiles=[NSMutableArray new];
                for(NSView *v in wheel.scroll.documentView.subviews)if([v isKindOfClass:SlotTile.class])[tiles addObject:v];
                if(tiles.count!=8){NSLog(@"Garden failure wheel tile count");return;}
                [tiles[0] performClick:nil];[tiles[3] performClick:nil];return;
            }
            case 45:{
                if([args containsObject:@"-starCheck"]){
                    [wheel back:nil];
                    if(wheel.buttons.firstObject.tag!=1)NSLog(@"Garden failure swapped slot");
                    [wheel dismiss:nil];
                }
                if(![args containsObject:@"-verifyDanceMenu"]){[timer invalidate];queue(@"quit");return;}
                [reminders.timer close];showWheel();clickRing(5);
                NSArray *titles=wheel.player.titles;
                if(titles.count<2){NSLog(@"Garden failure missing test clips");return;}
                wheel.player.search.stringValue=titles[1];[wheel.player filter];
                NSButton *clip=[[wheel.player.list.documentView subviews] firstObject];
                if(![clip.identifier isEqual:@"dance:clip:1"])NSLog(@"Garden failure search result");
                [clip performClick:nil];return;
            }
            case 46:
                if(!wheel.window.visible || !wheel.player.playing)NSLog(@"Garden failure transport");
                [wheel.player.play performClick:nil];w=wheel.window;label=@"danceSelection";break;
            case 47:
                if(!wheel.player.paused)NSLog(@"Garden failure pause");
                queue(@"dance:previous");return;
            case 48:
                if(wheel.player.paused)NSLog(@"Garden failure previous");
                queue(@"dance:stop");[wheel dismiss:nil];return;
            default:[timer invalidate];queue(@"quit");return;
        }
        NSRect panel=w.frame,actor=pet.frame;
        CGFloat gap=MAX(NSMinX(panel)-NSMaxX(actor),NSMinX(actor)-NSMaxX(panel));
        BOOL ring=[label isEqual:@"wheel"];
        if(ring){
            NSLog(@"Ring %.1fpx anchor %.3f %.3f tilt %.3f %.3f",NSWidth(panel)*w.backingScaleFactor,ringHead.x,ringHead.y,wheel.tilt.x,wheel.tilt.y);
            if(fabs(NSWidth(panel)*w.backingScaleFactor-300)>1 || ringHead.y==.5)NSLog(@"Garden failure ring anchor or size");
        }
        if((ring?!NSIntersectsRect(actor,panel):gap<10) || !NSContainsRect(NSInsetRect(screen,-1,-1),panel))NSLog(@"Garden failure position %@",label);
        NSLog(@"Garden dock %@ %@ gap=%.1f",label,NSMinX(panel)>=NSMaxX(actor)?@"right":@"left",gap);
        NSLog(@"GardenCheck %@ %ld",label,w.visible?(long)w.windowNumber:0L);
    }];
}
