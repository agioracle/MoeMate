// Disposable Player-only regression. The interactive variant waits for a real NSOpenPanel selection.
static void checkLibrary(NSArray *args){
    NSUInteger index=[args indexOfObject:@"-libraryTest"];
    if(index==NSNotFound || index+2>=args.count)return;
    BOOL interactive=[args containsObject:@"-libraryPicker"];
    __block NSInteger step=0,ticks=0;
    __block NSArray *ids=nil;
    [NSTimer scheduledTimerWithTimeInterval:1.75 repeats:YES block:^(NSTimer *timer){
        if(++ticks>(interactive?240:68)){NSLog(@"Library failure timeout %ld",(long)step);[timer invalidate];queue(@"quit");return;}
        if(modal || [menuStats[@"busy"] boolValue])return;
        NSWindow *w=wheel.window;
        NSString *label=nil;
        if(step>0 && (step<10 || step>14) && !w.visible){
            if(step==1){showWheel();return;}
            // Preserve the sheet and its navigation path across focus changes.
            [NSApp activateIgnoringOtherApps:YES];[w makeKeyAndOrderFront:nil];
        }
        NSArray *models=menuSource(menu,@"Characters").submenu.itemArray;
        NSInteger current=[models indexOfObjectPassingTest:^BOOL(NSMenuItem *item,NSUInteger i,BOOL *stop){return item.state==1;}];
        void (^press)(NSString *)=^(NSString *action){
            for(WheelButton *row in wheel.rows)if([row.row.representedObject isEqual:action] || [row.row.identifier isEqual:action]){
                [row performClick:nil];return;
            }
            NSLog(@"Library failure missing %@",action);
        };
        if(interactive && ((step==4 && current!=2) || (step==6 && current!=3)))return;
        switch(step++){
            case 0:
                showWheel();w=wheel.window;label=@"ring";break;
            case 1:clickRing(10);return;
            case 2:
                if(wheel.section!=0 || models.count!=2)NSLog(@"Library failure ring route");
                label=@"start";break;
            case 3:case 5:
                if(!commandIn(menu,@"import"))NSLog(@"Library failure import");
                if(interactive){press(@"import");return;}
                queue([@"open:" stringByAppendingString:args[index+(step==4?1:2)]]);return;
            case 4:if(current!=2)NSLog(@"Library failure import A");label=@"importA";break;
            case 6:
                if(models.count!=4 || current!=3){NSLog(@"Library failure import B");[timer invalidate];queue(@"quit");return;}
                ids=[models valueForKey:@"representedObject"];
                for(WheelButton *b in wheel.rows)if([b isKindOfClass:AvatarCard.class] && ![(AvatarCard *)b portrait].art){
                    step--;return;
                }
                label=@"library";break;
            case 7:press(ids[1]);return;
            case 8:if(current!=1)NSLog(@"Library failure switch");label=@"selected";break;
            case 9:press(@"character");return;
            case 10:w=character.panel;label=@"settings";break;
            case 11:[character.chibi performClick:nil];return;
            case 12:
                if(!character.chibi.state || !commandIn(menu,@"wear:chibi").state){step--;return;}
                w=character.panel;label=@"chibi";break;
            case 13:[character.chibi performClick:nil];return;
            case 14:
                if(character.chibi.state || commandIn(menu,@"wear:chibi").state){step--;return;}
                gardenBack(character.panel);return;
            case 15:press(@"Manage library");return;
            case 16:label=@"manage";break;
            case 17:press(@"Remove from library");return;
            case 18:if(interactive){label=@"profiles";break;}return;
            case 19:press([ids[2] stringByReplacingOccurrencesOfString:@"select:" withString:@"profile:"]);return;
            case 20:label=@"confirm";break;
            case 21:press([ids[2] stringByReplacingOccurrencesOfString:@"select:" withString:@"remove:"]);return;
            case 22:
                if(models.count!=3 || current!=1 || commandIn(menu,ids[2]))NSLog(@"Library failure remove");
                label=@"removed";break;
            case 23:press(@"demo");return;
            case 24:if(current!=0)NSLog(@"Library failure built-in");label=@"orbit";break;
            case 25:press(ids[3]);return;
            case 26:if(current!=2)NSLog(@"Library failure reselect");label=@"final";break;
            default:[timer invalidate];queue(@"quit");return;
        }
        if(!w.visible)NSLog(@"Library failure invisible %@",label);
        NSLog(@"LibraryShot %@ %ld %ld",label,(long)w.windowNumber,(long)pet.windowNumber);
    }];
}
