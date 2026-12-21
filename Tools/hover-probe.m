// Observe WindowServer hit testing on our disposable 210pt test player only.
// No clicks, keys or cross-app event injection. Stop if the user moves the cursor.
#import <Cocoa/Cocoa.h>
#import <unistd.h>
static CGRect rectFor(int pid,int width,int height,int *wid){
    NSArray *all=CFBridgingRelease(CGWindowListCopyWindowInfo(kCGWindowListOptionOnScreenOnly,kCGNullWindowID));
    *wid=0;
    for(NSDictionary *w in all){
        if([w[(id)kCGWindowOwnerPID] intValue]!=pid || ![w[(id)kCGWindowOwnerName] isEqual:@"MoeMate"])continue;
        CGRect r;
        if(!CGRectMakeWithDictionaryRepresentation((__bridge CFDictionaryRef)w[(id)kCGWindowBounds],&r))continue;
        if(r.size.width==width && r.size.height==height){
            *wid=[w[(id)kCGWindowNumber] intValue];return r;
        }
    }
    return CGRectZero;
}
static CGPoint cursor(void){
    CGEventRef e=CGEventCreate(NULL);CGPoint p=CGEventGetLocation(e);CFRelease(e);return p;
}
static BOOL nearPoint(CGPoint p){CGPoint now=cursor();return hypot(now.x-p.x,now.y-p.y)<2;}
int main(int argc,char **argv){@autoreleasepool{
    if(argc!=3)return 2;
    [NSApplication sharedApplication];
    int pid=atoi(argv[1]),wid=0,bar=0;
    if(pid<=1 || [NSRunningApplication runningApplicationWithProcessIdentifier:pid].processIdentifier!=pid)return 3;

    for(int attempt=0;attempt<240 && CGEventSourceSecondsSinceLastEventType(kCGEventSourceStateCombinedSessionState,kCGAnyInputEventType)<10;attempt++)usleep(500000);
    if(CGEventSourceSecondsSinceLastEventType(kCGEventSourceStateCombinedSessionState,kCGAnyInputEventType)<10)return 14;
    CGRect pet=rectFor(pid,210,300,&wid);
    CGPoint old=cursor(),last=old;
    if(!wid || CGRectContainsPoint(pet,old) || NSEvent.pressedMouseButtons)return 4;
    rectFor(pid,150,34,&bar);
    if(bar)return 5;
    CGFloat h=NSMaxY(NSScreen.screens.firstObject.frame);
    @try {
        for(int i=0;i<8;i++){
            if(!nearPoint(last) || NSEvent.pressedMouseButtons || !CGRectEqualToRect(pet,rectFor(pid,210,300,&wid)))return 6;
            CGFloat x[]={-58,-29,0,29,58,14,0,-98};
            CGPoint pt=CGPointMake(CGRectGetMidX(pet)+x[i],i==6?CGRectGetMidY(pet):CGRectGetMaxY(pet)-(i==7?15:25));
            if(!CGRectContainsPoint(pet,pt) || CGWarpMouseCursorPosition(pt)!=kCGErrorSuccess)return 7;
            last=pt;usleep(340000);
            if(!nearPoint(last)){fprintf(stderr,"Cursor moved outside probe position, stopped.\n");return 8;}
            CGRect frame=rectFor(pid,150,34,&bar);
            NSInteger hit=[NSWindow windowNumberAtPoint:NSMakePoint(pt.x,h-pt.y) belowWindowWithWindowNumber:0];
            printf("point=%d bar=%d hit=%ld pet=%d\n",i,bar,(long)hit,wid);
            if(!bar || !CGPointEqualToPoint(CGPointMake(CGRectGetMidX(pet),CGRectGetMaxY(pet)-25),CGPointMake(CGRectGetMidX(frame),CGRectGetMidY(frame))))return 9;
            if((i<5)!=(bar==hit) || (i==7 && hit==wid))return 10;
            if(i==4 || i==6){
                NSTask *shot=[NSTask new];shot.executableURL=[NSURL fileURLWithPath:@"/usr/sbin/screencapture"];
                NSString *path=i==4?@(argv[2]):[[@(argv[2]) stringByDeletingLastPathComponent] stringByAppendingPathComponent:@"actor.png"];
                shot.arguments=@[@"-o",@"-x", [NSString stringWithFormat:@"-l%d",i==4?bar:wid],path];
                if(![shot launchAndReturnError:nil])return 11;[shot waitUntilExit];if(shot.terminationStatus)return 12;
            }
        }
    }@finally{if(nearPoint(last))CGWarpMouseCursorPosition(old);}
    usleep(550000);rectFor(pid,150,34,&bar);
    if(bar)return 13;
    puts("PASS hidden before/after hover, bottom placement, five buttons, gap, center and clear corner");return 0;
}}
