// Real system cursor probe, scoped to the caller's disposable MoeMate process.
// No key/button injection, permission requests or capture of other applications.
#import <Cocoa/Cocoa.h>
#import <unistd.h>
static CGPoint cursor(void){
    CGEventRef event=CGEventCreate(NULL);CGPoint point=CGEventGetLocation(event);CFRelease(event);return point;
}
static BOOL near(CGPoint a,CGPoint b){return hypot(a.x-b.x,a.y-b.y)<2;}
static BOOL locked(void){
    NSDictionary *session=CFBridgingRelease(CGSessionCopyCurrentDictionary());
    return [session[@"CGSSessionScreenIsLocked"] boolValue];
}
int main(int argc,char **argv){@autoreleasepool{
    if(argc<3)return 2;
    NSString *mode=@(argv[1]);int pid=atoi(argv[2]);
    NSRunningApplication *app=[NSRunningApplication runningApplicationWithProcessIdentifier:pid];
    if(pid<=1 || ![app.bundleIdentifier isEqual:@"org.moemate.desktop"])return 3;
    CGRect pet=CGRectZero;int wid=0;
    for(NSDictionary *entry in CFBridgingRelease(CGWindowListCopyWindowInfo(kCGWindowListOptionOnScreenOnly|kCGWindowListExcludeDesktopElements,kCGNullWindowID))){
        if([entry[(id)kCGWindowOwnerPID] intValue]!=pid)continue;
        CGRect rect;
        if(CGRectMakeWithDictionaryRepresentation((__bridge CFDictionaryRef)entry[(id)kCGWindowBounds],&rect) && rect.size.width==210 && rect.size.height==300){
            pet=rect;wid=[entry[(id)kCGWindowNumber] intValue];break;
        }
    }
    if(!wid)return 4;
    CGPoint old=cursor();
    if([mode isEqual:@"status"] && argc==3){
        printf("{\"wid\":%d,\"x\":%.2f,\"y\":%.2f,\"left\":%.2f,\"top\":%.2f,\"idle\":%.2f,\"locked\":%s}\n",wid,old.x,old.y,pet.origin.x,pet.origin.y,CGEventSourceSecondsSinceLastEventType(kCGEventSourceStateHIDSystemState,kCGAnyInputEventType),locked()?"true":"false");return 0;
    }
    if(locked()){fprintf(stderr,"Desktop is locked; pointer check deferred.\n");return 11;}
    if([mode isEqual:@"capture"] && argc==4){
        NSTask *shot=[NSTask new];shot.executableURL=[NSURL fileURLWithPath:@"/usr/sbin/screencapture"];
        shot.arguments=@[@"-x",@"-o",[NSString stringWithFormat:@"-l%d",wid],@(argv[3])];
        if(![shot launchAndReturnError:nil])return 5;[shot waitUntilExit];return shot.terminationStatus;
    }
    if(NSEvent.pressedMouseButtons)return 6;
    if([mode isEqual:@"restore"] && argc==7){
        CGPoint origin=CGPointMake(atof(argv[3]),atof(argv[4])),expected=CGPointMake(atof(argv[5]),atof(argv[6]));
        if(!isfinite(origin.x+origin.y+expected.x+expected.y) || !near(old,expected))return 7;
        return CGWarpMouseCursorPosition(origin)==kCGErrorSuccess?0:8;
    }
    if(![mode isEqual:@"move"] || (argc!=6 && argc!=8))return 2;
    if(argc==8 && !near(old,CGPointMake(atof(argv[6]),atof(argv[7])))){
        fprintf(stderr,"Pointer changed before the next phase; kept user control.\n");return 7;
    }
    double x=atof(argv[3]),y=atof(argv[4]),duration=atof(argv[5]);
    if(!isfinite(x+y+duration) || x<0 || x>1 || y<0 || y>1 || duration<0 || duration>10)return 9;
    CGPoint target=CGPointMake(pet.origin.x+x*pet.size.width,pet.origin.y+(1-y)*pet.size.height);
    if(CGWarpMouseCursorPosition(target)!=kCGErrorSuccess)return 8;
    printf("{\"wid\":%d,\"oldX\":%.2f,\"oldY\":%.2f,\"x\":%.2f,\"y\":%.2f,\"left\":%.2f,\"top\":%.2f}\n",wid,old.x,old.y,target.x,target.y,pet.origin.x,pet.origin.y);fflush(stdout);
    uint32_t keys=CGEventSourceCounterForEventType(kCGEventSourceStateHIDSystemState,kCGEventKeyDown);
    for(int i=0;i<(int)(duration*50);i++){
        usleep(20000);
        if(locked()){fprintf(stderr,"Desktop locked during the test; stopped.\n");return 11;}
        if(!near(cursor(),target) || NSEvent.pressedMouseButtons || CGEventSourceCounterForEventType(kCGEventSourceStateHIDSystemState,kCGEventKeyDown)!=keys){
            CGPoint now=cursor();
            fprintf(stderr,"User input detected; stopped without restoring the cursor. pointer=%.2f,%.2f target=%.2f,%.2f buttons=%lu keyboardChanged=%d\n",now.x,now.y,target.x,target.y,(unsigned long)NSEvent.pressedMouseButtons,CGEventSourceCounterForEventType(kCGEventSourceStateHIDSystemState,kCGEventKeyDown)!=keys);return 7;
        }
        if([NSRunningApplication runningApplicationWithProcessIdentifier:pid].terminated)return 10;
    }
    return 0;
}}
