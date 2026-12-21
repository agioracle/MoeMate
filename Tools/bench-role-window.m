#import <Cocoa/Cocoa.h>
// Return only the explicitly requested player's 420-pixel role window at 1x or 2x backing scale.
int main(int argc,char **argv){@autoreleasepool{
 if(argc!=2)return 2;int pid=atoi(argv[1]);
 for(NSDictionary *w in CFBridgingRelease(CGWindowListCopyWindowInfo(kCGWindowListOptionOnScreenOnly|kCGWindowListExcludeDesktopElements,kCGNullWindowID))){
  if([w[(id)kCGWindowOwnerPID] intValue]!=pid || ![w[(id)kCGWindowOwnerName] hasPrefix:@"MoeMate"])continue;
  CGRect r;if(CGRectMakeWithDictionaryRepresentation((__bridge CFDictionaryRef)w[(id)kCGWindowBounds],&r) && ((fabs(r.size.width-420)<2 && r.size.height>=500 && r.size.height<=620) || (fabs(r.size.width-210)<2 && r.size.height>=250 && r.size.height<=320))){printf("%d\n",[w[(id)kCGWindowNumber] intValue]);return 0;}
 }return 1;
}}
