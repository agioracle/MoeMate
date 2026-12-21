// The isolated home test uses only its own window, controls and private profile.
static void pointerInput(NSPoint p,NSUInteger buttons,BOOL solid);
static void checkHome(NSString *run){
    __block NSInteger step=0,ticks=0;
    __block NSArray *models;
    [NSTimer scheduledTimerWithTimeInterval:1.15 repeats:YES block:^(NSTimer *timer){
        if(++ticks>98){NSLog(@"Home failure timeout %ld",(long)step);[timer invalidate];queue(@"quit");return;}
        if(modal || [menuStats[@"busy"] boolValue])return;
        NSWindow *w=home.window;
        NSString *shot=nil;
        void (^press)(NSString *)=^(NSString *key){
            NSButton *b=roleFind(home.body,key);
            if(!b || !b.enabled)NSLog(@"Home failure control %@",key);
            [b performClick:nil];
        };
        void (^open)(NSInteger)=^(NSInteger section){
            if(!wheel.window.visible)showWheel();[wheel openSection:section];
        };
        void (^row)(NSString *)=^(NSString *key){
            for(WheelButton *b in wheel.rows)if([b.row.identifier isEqual:key] || [b.row.representedObject isEqual:key]){
                [b performClick:nil];return;
            }
            NSLog(@"Home failure row %@",key);
        };
        void (^tuck)(int)=^(int side){
            NSRect screen=pet.screen.frame;
            NSPoint start=NSMakePoint(NSMidX(pet.frame),NSMidY(pet.frame));
            NSPoint end=NSMakePoint(side<0?NSMinX(screen)+1:NSMaxX(screen)-1,NSMidY(screen));
            pointerInput(start,1,YES);pointerInput(end,1,YES);pointerInput(end,0,YES);
            if(foldedSide!=side || pet.visible || !edgeTab.visible)NSLog(@"Home failure fold %d",side);
        };
        if(step==0){
            models=[menuSource(menu,@"Characters").submenu.itemArray valueForKey:@"representedObject"];
            if(models.count<4){NSLog(@"Home failure models");[timer invalidate];queue(@"quit");return;}
            if(![run isEqual:@"first"]){
                if(home.window.visible)NSLog(@"Home failure repeated tutorial");
                step=[run isEqual:@"restart"]?70:8;
            }
        }
        // PetalWindow intentionally closes on focus loss. Reopen via the same menu actions
        // when external clicks interrupt a replay, without changing production focus handling.
        if(step>=35 && step<=41 && (!wheel.window.visible || wheel.section!=6)){
            NSLog(@"Home replay reopening Desktop step %ld",(long)step);
            open(6);
            if(step>=38)row(@"Hide for apps");
            return;
        }
        if((step==9 || step==10 || step==32 || step==55 || step==58 || step==65 || step==71) &&
           (!wheel.window.visible || wheel.section!=7) && !home.window.visible){
            NSLog(@"Home replay reopening Settings step %ld",(long)step);
            open(7);return;
        }
        switch(step++){
            case 0:shot=@"welcome";break;
            case 1:{
                NSInteger i=[home.languages indexOfItemWithRepresentedObject:@"language:zh-Hans"];
                if(i<0){NSLog(@"Home failure language");return;}
                [home.languages selectItemAtIndex:i];[home pick:home.languages];return;
            }
            case 2:shot=@"language";break;
            case 3:press(@"next");return;
            case 4:press(@"previous");return;
            case 5:if(home.step)NSLog(@"Home failure back");press(@"skip");return;
            case 6:if(home.window.visible)NSLog(@"Home failure skip");w=pet;shot=@"skipped";break;
            case 8:open(7);return;
            case 9:w=wheel.window;shot=@"general";break;
            case 10:row(@"tour");return;
            case 11:shot=@"replay";break;
            case 12:press(@"next");return;
            case 13:shot=@"library";break;
            case 14:press(@"next");return;
            case 15:shot=@"interact";break;
            case 16:press(@"next");return;
            case 17:shot=@"edgeGuide";break;
            case 18:press(@"next");return;
            case 19:shot=@"timers";break;
            case 20:press(@"keys");return;
            case 21:w=guide;shot=@"keys";break;
            case 22:gardenBack(guide);return;
            case 23:press(@"finish");return;
            case 24:if(!wheel.window.visible)NSLog(@"Home failure return");row(@"appearance");return;
            case 25:home.hue.integerValue=217;home.saturation.integerValue=0;[home preview:nil];return;
            case 26:shot=@"mono";break;
            case 27:press(@"cancel");return;
            case 28:if(toneSat!=1)NSLog(@"Home failure cancel");row(@"appearance");return;
            case 29:home.presets.selectedSegment=1;home.hue.integerValue=47;home.saturation.integerValue=148;[home preview:nil];return;
            case 30:shot=@"color";break;
            case 31:press(@"apply");return;
            case 32:w=wheel.window;shot=@"applied";break;
            case 33:[wheel dismiss:nil];queue(models[2]);return;
            case 34:if(![menuStats[@"currentKey"] isEqual:models[2]]){step--;return;}open(6);return;
            case 35:row(@"fold");return;
            case 36:w=wheel.window;shot=@"desktop";break;
            case 37:row(@"Hide for apps");return;
            case 38:row(@"rule:org.moemate.fixture");return;
            case 39:if([blocked containsObject:@"org.moemate.fixture"])NSLog(@"Home failure rule removal");row(@"rule:com.apple.finder");return;
            case 40:w=wheel.window;shot=@"rules";break;
            case 41:row(@"rules-clear");return;
            case 42:if(blocked.count)NSLog(@"Home failure rules");[wheel dismiss:nil];tuck(-1);return;
            case 43:w=edgeTab;shot=@"left";break;
            case 44:[(NSButton *)edgeTab.contentView performClick:nil];return;
            case 45:if(hidden || !pet.visible)NSLog(@"Home failure left recall");w=pet;shot=@"reveal";break;
            case 46:tuck(1);return;
            case 47:w=edgeTab;shot=@"right";break;
            case 48:[drop openGarden:nil];return;
            case 49:if(hidden || !pet.visible)NSLog(@"Home failure tray");w=pet;shot=@"tray";break;
            case 50:tuck(-1);foldedScreen=@(-1);updateScreens();return;
            case 51:if(hidden || !NSContainsRect(NSScreen.screens.firstObject.visibleFrame,pet.frame))NSLog(@"Home failure unplug");w=pet;shot=@"screen";break;
            case 52:{
                tuck(-1);
                EventRef e=NULL;EventHotKeyID key={'MoeR',13};
                CreateEvent(NULL,kEventClassKeyboard,kEventHotKeyPressed,GetCurrentEventTime(),0,&e);
                SetEventParameter(e,kEventParamDirectObject,typeEventHotKeyID,sizeof(key),&key);
                OSStatus status=recallEvent(NULL,e,NULL);ReleaseEvent(e);
                if(status || hidden)NSLog(@"Home failure recovery");
                NSLog(@"Home recovery registered=%d",recallKey!=NULL);return;
            }
            case 53:queue(models[3]);return;
            case 54:if(![menuStats[@"currentKey"] isEqual:models[3]]){step--;return;}open(7);return;
            case 55:row(@"resetSettings");return;
            case 56:shot=@"confirm";break;
            case 57:press(@"cancel");return;
            case 58:if(!foldEnabled)NSLog(@"Home failure cancel reset");row(@"resetSettings");return;
            case 59:press(@"confirmReset");return;
            case 60:shot=@"reset";break;
            case 61:press(@"undoReset");return;
            case 62:shot=@"undo";break;
            case 63:press(@"cancel");return;
            case 64:[timer invalidate];queue(@"quit");return;
            case 70:open(7);return;
            case 71:row(@"appearance");return;
            case 72:shot=@"restart";break;
            default:[timer invalidate];queue(@"quit");return;
        }
        if(!w.visible)NSLog(@"Home failure invisible %@",shot);
        if([NSProcessInfo.processInfo.arguments containsObject:@"-renderRole"]){
            if(w!=pet){
                NSView *view=w.contentView;
                NSBitmapImageRep *rep=[view bitmapImageRepForCachingDisplayInRect:view.bounds];
                [view cacheDisplayInRect:view.bounds toBitmapImageRep:rep];
                NSString *root=[menuStats[@"portraitFolder"] stringByDeletingLastPathComponent];
                NSData *png=[rep representationUsingType:NSBitmapImageFileTypePNG properties:@{}];
                if(![png writeToFile:[root stringByAppendingPathComponent:[shot stringByAppendingString:@".png"]] atomically:YES])
                    NSLog(@"Home failure view export %@",shot);
            }
            if(!hidden)queue([@"roleCapture:" stringByAppendingString:shot]);
        }
        NSLog(@"HomeShot %@ %ld %ld %d %d %.4f %.2f %ld %lu",shot,(long)w.windowNumber,(long)(hidden?0:pet.windowNumber),foldEnabled,hidden,
              [menuStats[@"uiHueShift"] doubleValue],toneSat,(long)home.step,(unsigned long)blocked.count);
    }];
}
