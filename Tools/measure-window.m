// Inspect only the alpha channel of a previously captured QA window.
#import <Cocoa/Cocoa.h>
int main(int argc,char **argv){
    @autoreleasepool {
        if(argc!=2 && argc!=6)return 2;
        NSBitmapImageRep *img=[NSBitmapImageRep imageRepWithData:[NSData dataWithContentsOfFile:@(argv[1])]];
        if(!img || !img.hasAlpha)return 3;
        int x0=0,x1=(int)img.pixelsWide,y0=0,y1=(int)img.pixelsHigh;
        if(argc==6) {
            x0=MAX(0,atoi(argv[2]));y0=MAX(0,atoi(argv[3]));
            x1=MIN(x1,atoi(argv[4]));y1=MIN(y1,atoi(argv[5]));
        }
        if(x0>=x1 || y0>=y1)return 4;
        int count=0,empty=0,longest=0;
        for(int y=y0;y<y1;y++) {
            int row=0;
            for(int x=x0;x<x1;x++) if([img colorAtX:x y:y].alphaComponent>=.1)row++;
            count+=row;
            empty=row?0:empty+1;
            longest=MAX(empty,longest);
        }
        printf("%s rect=%d,%d..%d,%d solid=%d longestEmptyRowRun=%d\n",argv[1],x0,y0,x1,y1,count,longest);
    }
}
