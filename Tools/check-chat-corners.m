// Run against full-size, shadow-free captures from check-garden.py --star.
// xcrun clang -fobjc-arc -framework Cocoa Tools/check-chat-corners.m -o Evidence/corners
// Evidence/corners <capture-directory>
#import <Cocoa/Cocoa.h>

static BOOL check(NSString *file, CGFloat width, CGFloat radius) {
    NSBitmapImageRep *image=[NSBitmapImageRep imageRepWithData:[NSData dataWithContentsOfFile:file]];
    NSInteger w=image.pixelsWide,h=image.pixelsHigh;
    if((w!=width && w!=2*width) || h<width/6){
        fprintf(stderr,"Missing or scaled capture: %s\n",file.UTF8String);
        return NO;
    }
    CGFloat scale=w/width,center=radius*scale,mid=center-scale*.5;
    BOOL ok=YES;
    printf("%s (%ldx%ld) arc samples / 91:",file.lastPathComponent.UTF8String,(long)w,(long)h);
    for(int corner=0;corner<4;corner++){
        int count=0;
        if([image colorAtX:corner&1?w-1:0 y:corner&2?h-1:0].alphaComponent>.1)ok=NO;
        for(int degree=0;degree<=90;degree++){
            CGFloat angle=degree*M_PI/180;
            // Sample the gold stroke along its normal, allowing for antialiasing.
            for(int offset=-1;offset<=1;offset++){
                NSInteger x=floor(center-(mid+offset)*cos(angle));
                NSInteger y=floor(center-(mid+offset)*sin(angle));
                if(x<0 || y<0)continue;
                NSColor *c=[[image colorAtX:corner&1?w-1-x:x y:corner&2?h-1-y:y]
                            colorUsingColorSpace:NSColorSpace.sRGBColorSpace];
                if(c.alphaComponent>.45 && c.redComponent>.51 && c.greenComponent>.44 &&
                   c.blueComponent>.27 && c.redComponent>c.blueComponent+.08){count++;break;}
            }
        }
        printf(" %d",count);
        if(count<87)ok=NO;
    }
    puts(ok?" PASS":" FAIL");
    return ok;
}

int main(int argc,const char **argv){
    @autoreleasepool {
        if(argc!=2)return 2;
        NSString *dir=[NSString stringWithUTF8String:argv[1]];
        BOOL ok=check([dir stringByAppendingPathComponent:@"empty.png"],371,20);
        for(NSString *name in @[@"chat.png",@"chatLeft.png",@"chatRight.png"])
            ok &= check([dir stringByAppendingPathComponent:name],550,15);
        return ok?0:1;
    }
}
