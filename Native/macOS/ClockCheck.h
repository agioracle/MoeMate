// Isolated Player regression. Exercise AppKit targets, not system input or the global clock.
static NSButton *clockControl(NSView *view,NSString *name,NSInteger tag){
    for(NSView *v in view.subviews){
        if([v isKindOfClass:NSButton.class] && [v.identifier isEqual:name] && v.tag==tag)return (NSButton *)v;
        NSButton *found=clockControl(v,name,tag);if(found)return found;
    }
    return nil;
}
static void checkClocks(void){
    NSString *mode=argumentAfter(@"-clockTest");
    __block NSInteger step=0,ticks=0;
    [NSTimer scheduledTimerWithTimeInterval:1.25 repeats:YES block:^(NSTimer *timer){
        if(!pet || ++ticks>100){NSLog(@"Clock failure timeout %ld",(long)step);[timer invalidate];queue(@"quit");return;}
        if(modal)return;
        MMClockPage *a=reminders.alarms,*t=reminders.timers;
        NSWindow *w=nil;
        NSString *shot=nil;
        if([mode isEqual:@"due"]){
            if(step>=8){if(persistentNotice)NSLog(@"Clock failure pending");[timer invalidate];queue(@"quit");return;}
            if(!persistentNotice)return;
            if(step++%2){[noticeText performClick:nil];return;}
            w=noticeWindow;
            shot=[NSString stringWithFormat:@"due%ld",(long)(step+1)/2];
        }else if([mode isEqual:@"restore"]){
            switch(step++){
                case 0:queue(@"reminders");return;
                case 1:w=a.window;shot=@"restored";break;
                case 2:queue(@"countdown");return;
                case 3:w=t.window;shot=@"restoredTimers";break;
                default:if(persistentNotice)NSLog(@"Clock failure repeated");[timer invalidate];queue(@"quit");return;
            }
        }else{
            void (^press)(MMClockPage *,NSString *,NSInteger)=^(MMClockPage *page,NSString *op,NSInteger tag){
                NSButton *b=clockControl(page.scroll.documentView,op,tag);
                if(!b)NSLog(@"Clock failure missing %@ %ld",op,(long)tag);
                [b performClick:nil];
            };
            switch(step++){
                case 0:queue(@"reminders");return;
                case 1:w=a.window;shot=@"empty";break;
                case 2:
                    [a.add performClick:nil];a.entry.stringValue=@"喝杯水，休息一下";
                    [a.hour selectItemAtIndex:7];[a.minute selectItemAtIndex:35];
                    [a.days setSelected:NO forSegment:5];[a.days setSelected:NO forSegment:6];[a week:nil];
                    a.volume.integerValue=16;[a slide:nil];w=a.window;shot=@"editor";break;
                case 3:[a.timerLink performClick:nil];return;
                case 4:gardenBack(t.window);return;
                case 5:
                    if(!a.window.visible || a.editor.hidden || a.minute.indexOfSelectedItem!=35 ||
                       ![a.entry.stringValue isEqual:@"喝杯水，休息一下"] || [a mask]!=31)NSLog(@"Clock failure draft");
                    [a.save performClick:nil];return;
                case 6:
                    [a.add performClick:nil];a.entry.stringValue=@"给绿植浇水";[a.hour selectItemAtIndex:20];
                    a.sound.selectedSegment=0;[a soundChanged:nil];[a.save performClick:nil];return;
                case 7:press(a,@"toggle",1);return;
                case 8:w=a.window;shot=@"alarms";break;
                case 9:press(a,@"edit",0);a.entry.stringValue=@"早安，记得喝水";[a.save performClick:nil];return;
                case 10:queueChild(a.window,@"countdown");return;
                case 11:
                    [t.add performClick:nil];[t time:300];t.entry.stringValue=@"起身活动";
                    t.sound.selectedSegment=2;[t soundChanged:nil];
                    t.volume.integerValue=15;[t slide:nil];
                    if([NSProcessInfo.processInfo.arguments containsObject:@"-clockPicker"]){
                        [t.choose performClick:nil];return;
                    }
                    t.soundPath=argumentAfter(@"-clockWav");[t soundChanged:nil];return;
                case 12:[t.preview performClick:nil];w=t.window;shot=@"timerEdit";break;
                case 13:[t.save performClick:nil];return;
                case 14:[t.duration selectItemWithTag:1500];[t.quickStart performClick:nil];return;
                case 15:press(t,@"toggle",0);return;
                case 16:w=t.window;shot=@"paused";break;
                case 17:press(t,@"toggle",0);return;
                case 18:press(t,@"restart",1);return;
                case 19:w=t.window;shot=@"running";break;
                case 20:press(t,@"stop",1);return;
                case 21:w=t.window;shot=@"stopped";break;
                case 22:press(t,@"edit",1);[t.remove performClick:nil];return;
                case 23:w=t.window;shot=@"removed";break;
                case 24:gardenBack(t.window);return;
                case 25:w=a.window;shot=@"returned";break;
                default:[timer invalidate];queue(@"quit");return;
            }
        }
        if(!w.visible)NSLog(@"Clock failure invisible %@",shot);
        NSLog(@"ClockShot %@ %ld %ld",shot,(long)w.windowNumber,(long)pet.windowNumber);
    }];
}
