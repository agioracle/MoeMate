// Move only within the specified QA window and restore the previous position.
// Reports the actual WindowServer hit destination without generating clicks.
#import <Cocoa/Cocoa.h>
int main(int argc,char **argv) {
    @autoreleasepool {
        if(argc!=4)return 2;
        [NSApplication sharedApplication];
        int wid=atoi(argv[1]);
        CGPoint p=CGPointMake(atof(argv[2]),atof(argv[3]));
        CGFloat h=NSMaxY(NSScreen.screens.firstObject.frame);
        CGPoint screen=CGPointMake(p.x,h-p.y);
        NSArray *windows=CFBridgingRelease(CGWindowListCopyWindowInfo(kCGWindowListOptionIncludingWindow,wid));
        NSDictionary *window=windows.firstObject;
        CGRect frame;
        if(!window || ![@[@"MoeMate"] containsObject:window[(id)kCGWindowOwnerName]] ||
           !CGRectMakeWithDictionaryRepresentation((__bridge CFDictionaryRef)window[(id)kCGWindowBounds],&frame) ||
           !CGRectContainsPoint(frame,screen))return 3;
        NSPoint old=NSEvent.mouseLocation;
        if(CGWarpMouseCursorPosition(screen)!=kCGErrorSuccess)return 4;
        usleep(680000);
        NSPoint current=NSEvent.mouseLocation;
        if(hypot(current.x-p.x,current.y-p.y)>1)return 5;
        printf("at %.1f,%.1f target=%d hit=%ld\n",p.x,p.y,wid,[NSWindow windowNumberAtPoint:p belowWindowWithWindowNumber:0]);
        fflush(stdout);
        usleep(650000);
        if(hypot(NSEvent.mouseLocation.x-p.x,NSEvent.mouseLocation.y-p.y)<1)
            CGWarpMouseCursorPosition(CGPointMake(old.x,h-old.y));
    }
}
