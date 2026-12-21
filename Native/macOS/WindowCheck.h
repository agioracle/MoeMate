// Only used by the disposable P9 standalone test. Drive actual rows and child processes.
static void checkWindows(void){
    __block NSInteger phase=0,ticks=0;
    __block NSArray *keys=nil;
    [NSTimer scheduledTimerWithTimeInterval:1.6 repeats:YES block:^(NSTimer *timer){
        if(++ticks>88){NSLog(@"WindowCheck timeout %ld",(long)phase);[timer invalidate];queue(@"quit");return;}
        if([menuStats[@"busy"] boolValue])return;
        void (^press)(NSString *)=^(NSString *action){
            for(WheelButton *b in wheel.rows)if([b.row.representedObject isEqual:action]){
                [b performClick:nil];return;
            }
            NSLog(@"WindowCheck missing %@",action);
        };
        if(phase && !wheel.window.visible){[NSApp activateIgnoringOtherApps:YES];[wheel.window makeKeyAndOrderFront:nil];}
        PetProcess *a=pets[@1],*b=pets[@2];
        NSString *label=nil;
        switch(phase++){
            case 0:
                showWheel();[wheel openSection:0];
                keys=[menuSource(menu,@"Characters").submenu.itemArray valueForKey:@"representedObject"];return;
            case 1:label=@"library";break;
            case 2:press(@"petWindows");return;
            case 3:label=@"manager";break;
            case 4:press([@"spawn:" stringByAppendingString:keys[2]]);return;
            case 5:
                if(!a.ready){phase--;return;}
                if(![a.key isEqual:keys[2]])NSLog(@"WindowCheck wrong A");
                label=@"second";break;
            case 6:press([@"spawn:" stringByAppendingString:keys[3]]);return;
            case 7:
                if(!b.ready){phase--;return;}
                if(![b.key isEqual:keys[3]])NSLog(@"WindowCheck wrong B");
                label=@"three";break;
            case 8:press(@"pet:show:1");return;
            case 9:press(@"pet:home:2");return;
            case 10:label=@"reset";break;
            case 11:press(@"pet:close:1");return;
            case 12:if(a){phase--;return;}label=@"closed";break;
            case 13:press([@"spawn:" stringByAppendingString:keys[2]]);return;
            case 14:if(!a.ready){phase--;return;}label=@"reopened";break;
            case 15:channelSend(a.channel.fileDescriptor,@"testSwitch");return;
            case 16:
                if(![a.key isEqual:@"demo"]){phase--;return;}
                label=@"switched";break;
            case 17:[wheel back:nil];return;
            case 18:if(wheel.path.count)NSLog(@"WindowCheck wrong navigation");label=@"back";break;
            default:[timer invalidate];queue(@"quit");return;
        }
        NSLog(@"WindowShot %@ %ld %ld %d %ld %d %ld",label,(long)wheel.window.windowNumber,(long)pet.windowNumber,
            a.task.processIdentifier,(long)a.window,b.task.processIdentifier,(long)b.window);
    }];
}
