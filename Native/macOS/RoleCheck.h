// Local-only exercise of the real message editor, controls and standalone windows.
static NSButton *roleFind(NSView *view,NSString *name){
    if([view isKindOfClass:NSButton.class] && [view.identifier isEqual:name])return (NSButton *)view;
    for(NSView *child in view.subviews){NSButton *b=roleFind(child,name);if(b)return b;}
    return nil;
}
static void checkRole(BOOL restore){
    __block int phase=0,ticks=0;
    __block NSArray *keys;
    [NSTimer scheduledTimerWithTimeInterval:1.22 repeats:YES block:^(NSTimer *timer){
        if(++ticks>85){NSLog(@"Role failure timeout %d",phase);[timer invalidate];queue(@"quit");return;}
        if(modal || [menuStats[@"busy"] boolValue])return;
        NSString *shot=nil;NSWindow *window=roleMessages.window;
        RoleMessages *m=roleMessages;
        void (^click)(NSString *)=^(NSString *name){
            NSButton *button=roleFind(m.page,name);
            if(!button)NSLog(@"Role failure button %@",name);
            [button performClick:nil];
        };
        void (^pick)(NSString *,id)=^(NSString *key,id value){
            CharmChoice *p=m.controls[key];
            NSInteger i=[p indexOfItemWithRepresentedObject:value];
            if(i<0)NSLog(@"Role failure choice %@",key);
            else{[p selectItemAtIndex:i];[m chosen:p];}
        };
        NSString *identifier=[menuStats[@"messages"] firstObject][@"id"]?:@"";
        switch(phase++){
            case 0:keys=[menuSource(menu,@"Characters").submenu.itemArray valueForKey:@"representedObject"];
                if(keys.count<4){NSLog(@"Role failure models");[timer invalidate];queue(@"quit");return;}
                showWheel();[wheel openSection:7];wheel.tabs.selectedSegment=2;[wheel render:NO];return;
            case 1:window=wheel.window;shot=restore?@"restartSettings":@"settings";break;
            case 2:
                for(WheelButton *b in wheel.rows)if([b.row.representedObject isEqual:@"messages"]){[b performClick:nil];return;}
                NSLog(@"Role failure route");[timer invalidate];queue(@"quit");return;
            case 3:shot=restore?@"restart":@"empty";if(restore)phase=48;break;
            case 4:click(@"add");m.entry.stringValue=@"我先睡一会儿，晚安！";pick(@"trigger",@"sleep");pick(@"state",@"Sleep");pick(@"chance",@100);pick(@"response",@"smile");pick(@"prop",@3);return;
            case 5:shot=@"editor";break;
            case 6:click(@"preview");return;
            case 7:window=noticeWindow;shot=@"preview";break;
            case 8:click(@"save");return;
            case 9:shot=@"saved";break;
            case 10:click([@"toggle:" stringByAppendingString:identifier]);return;
            case 11:shot=@"disabled";break;
            case 12:click([@"toggle:" stringByAppendingString:identifier]);return;
            case 13:click([@"edit:" stringByAppendingString:identifier]);m.entry.stringValue=@"晚安，明天再一起玩吧。";click(@"save");return;
            case 14:click(@"add");m.entry.stringValue=@"{player}，{entity} 距离你 {distance} 米！这里是 {biome}。";pick(@"trigger",@"minecraft");pick(@"chance",@100);click(@"save");return;
            case 15:shot=@"both";break;
            case 16:[m.window.backButton performClick:nil];return;
            case 17:window=wheel.window;shot=@"returned";break;
            case 18:[wheel dismiss:nil];queue(@"dismiss");queue(@"sleep");return;
            case 19:window=noticeWindow;shot=@"sleep";break;
            case 20:queue(@"wake");queue(@"dismiss");return;
            case 21:queue(@"roleProbe:head");return;
            case 22:window=pet;shot=@"head";break;
            case 23:queue(@"roleProbe:left");return;
            case 24:window=pet;shot=@"left";break;
            case 25:NSLog(@"RoleUDP");return;
            case 26:return;
            case 27:window=noticeWindow;shot=@"minecraft";break;
            case 28:queue(@"roleProbe:alarm");return;
            case 29:queue(@"roleProbe:head");return;
            case 30:window=noticeWindow;shot=@"alarm";break;
            case 31:queue(@"dismiss");queue(@"chat");return;
            case 32:queue(@"gardenLines");return;
            case 33:window=chatPanel.panel;shot=@"reply";break;
            case 34:[chatPanel.panel close];queue([@"voiceFolder:" stringByAppendingString:argumentAfter(@"-badVoice")]);return;
            case 35:queue(@"roleProbe:head");return;
            case 36:queue(keys[2]);return;
            case 37:if(![menuStats[@"currentKey"] isEqual:keys[2]]){phase--;return;}[m list];[m.window makeKeyAndOrderFront:nil];return;
            case 38:shot=@"variant_a";break;
            case 39:click(@"add");m.entry.stringValue=@"欢迎回来！";pick(@"trigger",@"hello");click(@"save");return;
            case 40:click([@"edit:" stringByAppendingString:identifier]);click(@"remove");return;
            case 41:shot=@"removed";break;
            case 42:queue(keys[3]);return;
            case 43:if(![menuStats[@"currentKey"] isEqual:keys[3]]){phase--;return;}[m list];[m.window makeKeyAndOrderFront:nil];return;
            case 44:shot=@"variant_b";break;
            case 45:queue(keys[1]);return;
            case 46:if(![menuStats[@"currentKey"] isEqual:keys[1]]){phase--;return;}[m list];[m.window makeKeyAndOrderFront:nil];return;
            case 47:shot=@"restored";break;
            case 48:if(!restore){[m.window close];showWheel();[wheel openSection:7];wheel.tabs.selectedSegment=1;[wheel render:NO];phase=50;return;}queue(@"fx:unload");return;
            case 49:shot=@"restartUnload";phase=80;break;
            case 50:
                for(NSView *v in wheel.scroll.documentView.subviews)if([v.identifier isEqual:@"fx:voice"]){
                    [wheel inlineChange:(NSSlider *)v];return;
                }
                NSLog(@"Role failure slider");return;
            case 51:window=wheel.window;shot=@"audio";break;
            case 52:
                for(WheelButton *b in wheel.rows)if([b.row.identifier isEqual:@"Voice & effects"]){[b performClick:nil];return;}
                NSLog(@"Role failure voice submenu");return;
            case 53:window=wheel.window;shot=@"voice";break;
            case 54:[wheel dismiss:nil];queue([@"voiceFolder:" stringByAppendingString:argumentAfter(@"-legacyVoice")]);return;
            case 55:[m list];[m.window makeKeyAndOrderFront:nil];return;
            case 56:shot=@"legacy";break;
            case 57:queue([@"voiceFolder:" stringByAppendingString:argumentAfter(@"-goodVoice")]);return;
            case 58:if([menuStats[@"voiceCount"] intValue]!=3){phase--;return;}shot=@"pack";break;
            case 59:[m.window close];queue(@"roleProbe:quiet");return;
            case 60:return;
            case 61:window=noticeWindow;shot=@"quiet";break;
            case 62:queue(@"dismiss");queue(@"roleProbe:override");return;
            case 63:return;
            case 64:window=noticeWindow;shot=@"override";break;
            case 65:queue(@"dismiss");return;
            default:[timer invalidate];queue(@"quit");return;
        }
        if(!window.visible)NSLog(@"Role failure invisible %@",shot);
        if([NSProcessInfo.processInfo.arguments containsObject:@"-renderRole"]){
            // Only the app's own test view hierarchy. Never read screen pixels or other windows.
            if(window!=pet){
                NSView *view=window.contentView;
                NSBitmapImageRep *rep=[view bitmapImageRepForCachingDisplayInRect:view.bounds];
                [view cacheDisplayInRect:view.bounds toBitmapImageRep:rep];
                NSString *root=[menuStats[@"portraitFolder"] stringByDeletingLastPathComponent];
                NSData *png=[rep representationUsingType:NSBitmapImageFileTypePNG properties:@{}];
                if(![png writeToFile:[root stringByAppendingPathComponent:[shot stringByAppendingString:@".png"]] atomically:YES])
                    NSLog(@"Role failure view export %@",shot);
            }
            queue([@"roleCapture:" stringByAppendingString:shot]);
        }
        NSLog(@"RoleShot %@ %ld %ld %lu %@ %@",shot,(long)window.windowNumber,(long)pet.windowNumber,(unsigned long)[menuStats[@"messages"] count],menuStats[@"voiceCount"],noticeText.attributedTitle.string?:@"");
    }];
}
