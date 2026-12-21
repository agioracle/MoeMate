#import <Cocoa/Cocoa.h>
// Return metadata only for the explicitly requested MoeMate process/window.
int main(int argc,char **argv){@autoreleasepool{
    if(argc<2)return 2;
    int pid=atoi(argv[1]);
    for(NSDictionary *window in CFBridgingRelease(CGWindowListCopyWindowInfo(kCGWindowListOptionOnScreenOnly|kCGWindowListExcludeDesktopElements,kCGNullWindowID))){
        if([window[(id)kCGWindowOwnerPID] intValue]!=pid)continue;
        if(argc>2 && [window[(id)kCGWindowNumber] intValue]!=atoi(argv[2]))continue;
        if(![window[(id)kCGWindowOwnerName] hasPrefix:@"MoeMate"])continue;
        CGRect bounds;
        if(!CGRectMakeWithDictionaryRepresentation((__bridge CFDictionaryRef)window[(id)kCGWindowBounds],&bounds) || bounds.size.height<(argc>2?40:200))continue;
        printf("%d %.0f %.0f\n",[window[(id)kCGWindowNumber] intValue],bounds.size.width,bounds.size.height);return 0;
    }
    return 1;
}}
