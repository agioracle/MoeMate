// Fixture commands can only target the disposable player's own pack library.
static void checkPacks(void){
    __block NSUInteger i=0,ticks=0;
    __block NSArray *steps,*actors;
    [NSTimer scheduledTimerWithTimeInterval:.62 repeats:YES block:^(NSTimer *timer){
        if(++ticks>160){NSLog(@"PackFailure timeout");[timer invalidate];queue(@"quit");return;}
        if(shelf.working || [menuStats[@"busy"] boolValue])return;
        NSString *root=[menuStats[@"portraitFolder"] stringByDeletingLastPathComponent];
        if(!steps){
            steps=[NSArray arrayWithContentsOfFile:[root stringByAppendingPathComponent:@"steps.plist"]];
            actors=[menuSource(menu,@"Characters").submenu.itemArray valueForKey:@"representedObject"];
            showWheel();[wheel openSection:3];
            for(WheelButton *b in wheel.rows)if([b.row.identifier isEqual:@"Content packs"]){[b performClick:nil];break;}
            if(!steps.count || !shelf)NSLog(@"PackFailure entry");
            return;
        }
        if(i>=steps.count){[timer invalidate];queue(@"quit");return;}
        NSDictionary *s=steps[i++];
        NSString *key=s[@"shot"],*click=s[@"click"];
        if(s[@"actor"]){queue(actors[[s[@"actor"] integerValue]]);return;}
        if(s[@"file"]){
            NSString *path=[root stringByAppendingPathComponent:[s[@"file"] lastPathComponent]];
            if(s[@"replace"])shelf.source=path;else [shelf loadFile:path kind:s[@"kind"]?:@""];
        }
        if(s[@"fields"])for(NSString *name in s[@"fields"])shelf.fields[name].stringValue=s[@"fields"][name];
        if(s[@"accept"])shelf.rights.state=NSControlStateValueOn;
        if(s[@"export"]){
            NSString *name=[s[@"archive"] lastPathComponent]?:@"created.moepack";
            if([name.pathExtension isEqual:@"moepack"])[shelf exportTo:[root stringByAppendingPathComponent:name]];
        }
        if(s[@"request"])[shelf run:s[@"request"]];
        if(click){
            NSButton *b=[click isEqual:@"back"]?shelf.window.backButton:roleFind(shelf.page,click);
            if(!b || !b.enabled)NSLog(@"PackFailure button %@",click);
            [b performClick:nil];
        }
        if(key){
            if([key isEqual:@"other"] && roleFind(shelf.page,@"apply").enabled)NSLog(@"PackFailure wrong character");
            if([key isEqual:@"bound"] && !roleFind(shelf.page,@"apply").enabled)NSLog(@"PackFailure binding");
            if(([key isEqual:@"updated"] || [key isEqual:@"rollback"]) && ![shelf.db[@"packs"][1][@"version"] isEqual:([key isEqual:@"updated"]?@"2.0.0":@"1.0.0")])NSLog(@"PackFailure version");
            if(!shelf.window.visible || ![shelf.screen isEqual:s[@"screen"]] || ![[shelf.db[@"packs"] valueForKey:@"id"] isEqual:s[@"rows"]])
                NSLog(@"PackFailure state %@ %@ %@",key,shelf.screen,[shelf.db[@"packs"] valueForKey:@"id"]);
            NSView *v=shelf.window.contentView;
            NSBitmapImageRep *rep=[v bitmapImageRepForCachingDisplayInRect:v.bounds];
            [v cacheDisplayInRect:v.bounds toBitmapImageRep:rep];
            NSData *data=[rep representationUsingType:NSBitmapImageFileTypePNG properties:@{}];
            if(![data writeToFile:[root stringByAppendingPathComponent:[[key lastPathComponent] stringByAppendingString:@".png"]] atomically:YES])NSLog(@"PackFailure capture");
            queue([@"roleCapture:" stringByAppendingString:key]);NSLog(@"PackShot %@",key);
        }
    }];
}
