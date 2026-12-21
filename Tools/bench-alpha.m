#import <Cocoa/Cocoa.h>
int main(int argc,char **argv){@autoreleasepool{
    if(argc!=2)return 2;
    NSBitmapImageRep *img=[NSBitmapImageRep imageRepWithData:[NSData dataWithContentsOfFile:@(argv[1])]];
    if(!img || !img.hasAlpha)return 3;
    int w=(int)img.pixelsWide,h=(int)img.pixelsHigh,lo=h,hi=-1,left=w,right=-1,n=0;
    for(int y=0;y<h;y+=4)for(int x=0;x<w;x+=4){
        if([img colorAtX:x y:y].alphaComponent>=.1){
            lo=MIN(lo,y);hi=MAX(hi,y);left=MIN(left,x);right=MAX(right,x);n++;
        }
    }
    printf("%d %d %d %d %d %d %d\n",w,h,left,lo,MAX(0,right-left+4),MAX(0,hi-lo+4),n*16);
}}
