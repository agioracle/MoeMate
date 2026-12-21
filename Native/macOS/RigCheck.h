// Drive the actual native rows, never system-wide input.
static void checkRigMenu(void){
    __block NSInteger i=0,ticks=0;
    NSArray *steps=@[@"show",@"Rig response",@"#response",@"Head yaw",@"#yaw",@"rig:yaw:30",@"show",@"Rig response",@"Happy",@"#mapping",@"show",@"Clothing layers",@"#clothing"];
    [NSTimer scheduledTimerWithTimeInterval:.75 repeats:YES block:^(NSTimer *timer){
        if(++ticks>45){NSLog(@"RigFailure timeout");[timer invalidate];queue(@"quit");return;}
        if([menuStats[@"busy"] boolValue] || modal)return;
        if(i>=steps.count){[timer invalidate];queue(@"quit");return;}
        NSString *step=steps[i++];
        if([step isEqual:@"show"]){
            if(!wheel.window.visible)showWheel();
            [wheel openSection:i>10?3:4];return;
        }
        if(!wheel.window.visible){
            [NSApp activateIgnoringOtherApps:YES];[wheel.window makeKeyAndOrderFront:nil];
        }
        if([step hasPrefix:@"#"]){
            NSView *v=wheel.window.contentView;
            NSBitmapImageRep *rep=[v bitmapImageRepForCachingDisplayInRect:v.bounds];
            [v cacheDisplayInRect:v.bounds toBitmapImageRep:rep];
            NSString *dir=[menuStats[@"portraitFolder"] stringByDeletingLastPathComponent];
            NSString *path=[dir stringByAppendingPathComponent:[[step substringFromIndex:1] stringByAppendingString:@".png"]];
            [[rep representationUsingType:NSBitmapImageFileTypePNG properties:@{}] writeToFile:path atomically:YES];
            NSLog(@"RigShot %@",step);return;
        }
        for(WheelButton *b in wheel.rows){
            if([b.row.identifier isEqual:step] || [b.row.representedObject isEqual:step]){[b performClick:nil];return;}
        }
        NSLog(@"RigFailure missing %@",step);
    }];
}
