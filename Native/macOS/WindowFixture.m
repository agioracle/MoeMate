// Standalone AppKit peer for manual and CI desktop QA. It owns only its test
// windows, consumes no input from other processes and never sends input.
#import <Cocoa/Cocoa.h>
@interface Surface : NSView
@end
@implementation Surface
-(BOOL)acceptsFirstMouse:(NSEvent *)event {return YES;}
-(void)mouseDown:(NSEvent *)event {
    printf("click window=%ld at %.1f %.1f\n",(long)self.window.windowNumber,event.locationInWindow.x,event.locationInWindow.y);
    fflush(stdout);
}
@end
static NSWindow *makeWindow(NSRect rect,NSColor *color) {
    NSWindow *w=[[NSWindow alloc] initWithContentRect:rect styleMask:NSWindowStyleMaskBorderless backing:NSBackingStoreBuffered defer:NO];
    w.backgroundColor=color;
    w.hasShadow=NO;
    w.releasedWhenClosed=NO;
    w.contentView=[[Surface alloc] initWithFrame:w.contentView.bounds];
    [w orderFrontRegardless];
    return w;
}
int main(int argc,char **argv) {
    @autoreleasepool {
        if(argc<2)return 2;
        [NSApplication sharedApplication];
        [NSApp setActivationPolicy:NSApplicationActivationPolicyAccessory];
        NSString *path=@(argv[1]);
        BOOL passive=argc==3 && [@(argv[2]) isEqual:@"--passive"];
        __block NSWindow *seat=nil,*cover=nil,*back=nil;
        __block NSString *last=nil;
        __block NSInteger ticks=0;
        [NSTimer scheduledTimerWithTimeInterval:.1 repeats:YES block:^(NSTimer *timer) {
            if(++ticks>12000)[NSApp terminate:nil];
            NSString *line=[NSString stringWithContentsOfFile:path encoding:NSUTF8StringEncoding error:nil];
            if(!line || [line isEqual:last]){
                if(passive && seat.visible){
                    [seat orderFrontRegardless];
                    if(cover.visible)[cover orderFrontRegardless];
                }
                return;
            }
            last=line;
            if([line hasPrefix:@"quit"]) [NSApp terminate:nil];
            if([line hasPrefix:@"clear"]) { [seat orderOut:nil];[cover orderOut:nil];[back orderOut:nil];return; }
            double x,y,width,height,cut;
            if(sscanf(line.UTF8String,"%lf %lf %lf %lf %lf",&x,&y,&width,&height,&cut)!=5)return;
            if(cut<=0) [cover orderOut:nil];
            NSRect r=NSMakeRect(x,y-height,width,height);
            if(!back)back=makeWindow(NSMakeRect(x,y,width,350),NSColor.darkGrayColor);
            [back setFrame:NSMakeRect(x,y-210,width,535) display:YES];
            if(passive)[back orderOut:nil];else [back orderFrontRegardless];
            if(!seat)seat=makeWindow(r,NSColor.systemTealColor);
            seat.ignoresMouseEvents=passive;[seat setFrame:r display:YES];[seat orderFrontRegardless];
            if(cut>0){
                r=NSMakeRect(x+width/2-cut,y-80,cut,300);
                if(!cover)cover=makeWindow(r,NSColor.systemIndigoColor);
                cover.ignoresMouseEvents=passive;[cover setFrame:r display:YES];[cover orderFrontRegardless];
            }
            printf("seat=%ld back=%ld cover=%ld geometry=%s\n",seat.windowNumber,back.windowNumber,cover.windowNumber,line.UTF8String);
            fflush(stdout);
        }];
        [NSApp run];
    }
    return 0;
}
