// Isolated, opt-in Player verification. No synthetic system input.
static void checkDanceLink(BOOL audio){
    __block NSInteger phase=0,ticks=0;
    __block NSArray *keys=nil;
    [NSTimer scheduledTimerWithTimeInterval:1.55 repeats:YES block:^(NSTimer *timer){
        if(++ticks>65){NSLog(@"Link failure timeout %ld",(long)phase);[timer invalidate];queue(@"quit");return;}
        if([menuStats[@"busy"] boolValue])return;
        PetProcess *a=pets[@1],*b=pets[@2];
        if(phase>0 && !wheel.window.visible){[NSApp activateIgnoringOtherApps:YES];[wheel.window makeKeyAndOrderFront:nil];}
        void (^press)(NSString *)=^(NSString *action){
            for(NSView *view in wheel.player.subviews)
                if([view isKindOfClass:NSButton.class] && [view.identifier isEqual:action]){[(NSButton *)view performClick:nil];return;}
            NSLog(@"Link failure missing %@",action);
        };
        NSString *label=nil;
        switch(phase++){
            case 0:
                showWheel();[wheel openSection:5];
                keys=[menuSource(menu,@"Characters").submenu.itemArray valueForKey:@"representedObject"];
                if(keys.count<4){NSLog(@"Link failure models");[timer invalidate];queue(@"quit");return;}
                launchWindow(keys[2],@"A");return;
            case 1:if(!a.ready){phase--;return;}launchWindow(keys[3],@"B");return;
            case 2:if(!b.ready){phase--;return;}label=@"ready";break;
            case 3:press(@"transport");return;
            case 4:return;
            case 5:label=@"playing";break;
            case 6:press(@"transport");return;
            case 7:label=@"paused";break;
            case 8:
                for(NSView *v in wheel.player.subviews)if([v isKindOfClass:DanceScrubber.class]){
                    [(DanceScrubber *)v seekAt:NSWidth(v.frame)*.7];return;
                }
                NSLog(@"Link failure scrubber");return;
            case 9:label=@"seek";break;
            case 10:press(@"transport");return;
            case 11:label=@"resumed";break;
            case 12:press(@"dance:next");return;
            case 13:label=@"next";break;
            case 14:press(@"dance:previous");return;
            case 15:label=@"previous";break;
            case 16:windowCommand(@"pet:close:1");return;
            case 17:if(a){phase--;return;}launchWindow(keys[2],@"A");return;
            case 18:if(!a.ready){phase--;return;}return;
            case 19:label=@"rejoined";break;
            case 20:queue(@"dance:sync");return;
            case 21:label=@"detached";break;
            case 22:queue(@"dance:sync");return;
            case 23:label=@"attached";break;
            case 24:press(@"dance:stop");return;
            case 25:label=@"stopped";break;
            case 26:queue(@"dance:pin:3");return;
            case 27:return;
            case 28:label=@"procedural";break;
            case 29:press(@"dance:stop");[wheel openSection:7];wheel.tabs.selectedSegment=4;[wheel.path addObject:@"Dance settings"];[wheel render:NO];return;
            case 30:label=@"settings";break;
            case 31:
                if(!audio){phase=45;return;}
                queue(@"audioRule:org.moemate.nonexistent-test");queue(@"dance:listen");return;
            case 32:NSLog(@"LinkNoise");return;
            case 33:case 34:return;
            case 35:label=@"blocked";break;
            case 36:{
                NSMenuItem *item=commandIn(menu,@"audioRule:com.apple.finder");
                if(!item){NSLog(@"Link failure finder");return;}
                [drop choose:item];return;
            }
            case 37:[wheel openSection:5];return;
            case 38:label=@"automatic";break;
            case 39:queue(@"audioRule:com.apple.finder");return;
            case 40:label=@"gated";break;
            case 41:queue(@"audioRule:");return;
            case 42:label=@"any";break;
            case 43:press(@"dance:stop");return;
            case 44:label=@"off";break;
            case 45:NSLog(@"LinkChangeFixture");return;
            case 46:queue(@"dance:clip:1");return;
            case 47:return;
            case 48:label=@"fallback";break;
            case 49:queue(@"dance:clip:0");return;
            case 50:label=@"recovered";break;
            default:[timer invalidate];queue(@"quit");return;
        }
        NSLog(@"LinkShot %@ %lld %ld %ld %d %ld %d %ld",label,(long long)(NSDate.date.timeIntervalSince1970*1000),(long)wheel.window.windowNumber,(long)pet.windowNumber,
              a.task.processIdentifier,(long)a.window,b.task.processIdentifier,(long)b.window);
    }];
}
