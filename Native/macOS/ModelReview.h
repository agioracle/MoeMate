// The player retains the reviewed path and digest. The UI can only accept the same ticket.
@interface ModelReview : NSObject
@property(nonatomic,strong) PetalPanel *panel;
@property(nonatomic,copy) NSString *token;
-(void)show:(NSDictionary *)m;
@end
static ModelReview *modelReview;
@implementation ModelReview
-(void)choose:(NSButton *)button {
    if(button.tag==1)queue([@"confirmModel:" stringByAppendingString:_token]);
    [_panel close];_panel=nil;
}
-(void)show:(NSDictionary *)m {
    [_panel close];
    _token=m[@"ticket"];
    _panel=[[PetalPanel alloc] initWithContentRect:NSMakeRect(0,0,448,424) styleMask:NSWindowStyleMaskTitled|NSWindowStyleMaskClosable backing:NSBackingStoreBuffered defer:NO];
    _panel.level=NSFloatingWindowLevel;_panel.releasedWhenClosed=NO;_panel.hidesOnDeactivate=NO;
    _panel.title=tr([m[@"replace"] boolValue]?@"Update current VRM…":@"Import VRM…");
    NSView *card=clockCard(_panel.contentView,NSMakeRect(20,85,408,278));
    clockLabel(card,m[@"name"],NSMakeRect(15,230,378,33),20).toolTip=m[@"name"];
    NSArray *labels=@[@"Author",@"License",@"Meshes",@"Bones",@"Expressions",@"SHA-256"];
    NSArray *values=@[m[@"author"],m[@"license"],[NSString stringWithFormat:@"%@  ·  %@  ·  %.1f MiB",m[@"format"],m[@"meshes"],[m[@"bytes"] doubleValue]/1048576],m[@"bones"],m[@"expressions"],m[@"hash"]];
    for(int i=0;i<6;i++){
        clockLabel(card,tr(labels[i]),NSMakeRect(15,193-35*i,105,25),14).textColor=accent();
        clockLabel(card,values[i],NSMakeRect(122,193-35*i,272,25),14).toolTip=values[i];
    }
    NSButton *accept=nil;
    for(int i=0;i<2;i++){
        NSString *label=i?([m[@"replace"] boolValue]?@"Keep settings":@"Import"):@"Cancel";
        NSButton *b=[StarButton buttonWithTitle:tr(label) target:self action:@selector(choose:)];
        b.tag=i;b.frame=NSMakeRect(20+i*211,22,197,43);petalControl(b);fitControl(b,b.title);[_panel.contentView addSubview:b];
        if(i)accept=b;
    }
    [NSApp activateIgnoringOtherApps:YES];[_panel makeKeyAndOrderFront:nil];
    NSArray *args=NSProcessInfo.processInfo.arguments;
    if([args containsObject:@"-desktopTrace"] && [argumentAfter(@"-motionCheck") isEqual:@"review"] && [argumentAfter(@"-instance") hasPrefix:@"p20_"]){
        NSView *v=_panel.contentView;
        NSString *root=[menuStats[@"portraitFolder"] stringByDeletingLastPathComponent];
        NSBitmapImageRep *rep=[v bitmapImageRepForCachingDisplayInRect:v.bounds];
        [v cacheDisplayInRect:v.bounds toBitmapImageRep:rep];
        NSData *png=[rep representationUsingType:NSBitmapImageFileTypePNG properties:@{}];
        [png writeToFile:[root stringByAppendingPathComponent:[_token stringByAppendingString:@".png"]] atomically:YES];
        [accept performClick:nil];
    }
}
@end
void MMModelReview(const char *json){
    NSDictionary *data=[NSJSONSerialization JSONObjectWithData:[@(json) dataUsingEncoding:NSUTF8StringEncoding] options:0 error:nil];
    mainCall(^{if(!modelReview)modelReview=[ModelReview new];[modelReview show:data];});
}
