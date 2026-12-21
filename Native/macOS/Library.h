#import <ImageIO/ImageIO.h>
static NSDictionary *menuStats;
// Read only the GLB metadata and the embedded image. Never resolve external URIs.
static uint32_t glbWord(NSData *data,NSUInteger offset){
    uint32_t v=0;
    if(offset+4<=data.length)[data getBytes:&v range:NSMakeRange(offset,4)];
    return CFSwapInt32LittleToHost(v);
}
static id glbAt(NSArray *a,NSNumber *index){
    return [a isKindOfClass:NSArray.class] && [index isKindOfClass:NSNumber.class] && index.unsignedIntegerValue<a.count?a[index.unsignedIntegerValue]:nil;
}
static NSImage *readPortrait(NSString *path){
    NSFileHandle *file=[NSFileHandle fileHandleForReadingAtPath:path];
    if(!file)return nil;
    @try{
        NSData *head=[file readDataOfLength:20];
        uint32_t size=glbWord(head,12);
        if(glbWord(head,0)!=0x46546c67 || !size || size>16*1024*1024 || glbWord(head,16)!=0x4e4f534a)return nil;
        NSDictionary *doc=[NSJSONSerialization JSONObjectWithData:[file readDataOfLength:size] options:0 error:nil];
        NSDictionary *ext=doc[@"extensions"];
        NSNumber *image=ext[@"VRMC_vrm"][@"meta"][@"thumbnailImage"];
        if(!image)image=glbAt(doc[@"textures"],ext[@"VRM"][@"meta"][@"texture"])[@"source"];
        NSDictionary *view=glbAt(doc[@"bufferViews"],glbAt(doc[@"images"],image)[@"bufferView"]);
        NSData *bin=[file readDataOfLength:8];
        NSUInteger length=[view[@"byteLength"] unsignedIntegerValue],start=[view[@"byteOffset"] unsignedIntegerValue];
        if(!length || length>8*1024*1024 || [view[@"buffer"] integerValue] || glbWord(bin,4)!=0x004e4942 ||
           start>glbWord(bin,0) || length>glbWord(bin,0)-start)return nil;
        [file seekToFileOffset:28+size+start];
        NSData *data=[file readDataOfLength:length];
        if(data.length!=length)return nil;
        CGImageSourceRef source=CGImageSourceCreateWithData((__bridge CFDataRef)data,NULL);
        if(!source)return nil;
        NSDictionary *opts=@{(__bridge NSString *)kCGImageSourceCreateThumbnailFromImageAlways:@YES,
                             (__bridge NSString *)kCGImageSourceThumbnailMaxPixelSize:@384,
                             (__bridge NSString *)kCGImageSourceCreateThumbnailWithTransform:@YES};
        CGImageRef cg=CGImageSourceCreateThumbnailAtIndex(source,0,(__bridge CFDictionaryRef)opts);
        CFRelease(source);
        if(!cg)return nil;
        NSImage *avatar=[[NSImage alloc] initWithCGImage:cg size:NSZeroSize];CGImageRelease(cg);return avatar;
    }@catch(NSException *error){return nil;}
    @finally{[file closeFile];}
}
@interface AvatarMedallion : NSView
@property(nonatomic,strong) NSImage *art;
-(void)load:(NSString *)key path:(NSString *)file;
@end
@implementation AvatarMedallion
-(BOOL)isFlipped{return YES;}
-(NSView *)hitTest:(NSPoint)p{return nil;}
-(void)load:(NSString *)key path:(NSString *)file{
    static NSCache *cache;
    static NSOperationQueue *jobs;
    static dispatch_once_t once;
    dispatch_once(&once,^{
        cache=[NSCache new];cache.countLimit=48;
        jobs=[NSOperationQueue new];jobs.maxConcurrentOperationCount=2;
    });
    self.identifier=key;self.art=[cache objectForKey:key];self.needsDisplay=YES;
    if(self.art)return;
    NSString *folder=menuStats[@"portraitFolder"];
    NSString *name=[key isEqual:@"demo"]?@"demo":[key hasPrefix:@"select:"]?[key substringFromIndex:7]:nil;
    NSString *generated=nil;
    if([folder isKindOfClass:NSString.class] && name.length && [name isEqual:name.lastPathComponent])
        generated=[folder stringByAppendingPathComponent:[name stringByAppendingPathExtension:@"png"]];
    // First visit from a user profile may precede any load of the bundled robot.
    NSURL *robot=([key isEqual:@"demo"] && !file.length)?[NSBundle.mainBundle.builtInPlugInsURL URLByAppendingPathComponent:@"MoeDesktop.bundle/Contents/Resources/Orbit.png"]:nil;
    if(!file.length && !generated && !robot)return;
    __weak AvatarMedallion *weak=self;
    [jobs addOperationWithBlock:^{
        if(!weak)return;
        NSImage *image=file.length?readPortrait(file):nil;
        if(!image && generated)image=[[NSImage alloc] initWithContentsOfFile:generated];
        if(!image && robot)image=[[NSImage alloc] initWithContentsOfURL:robot];
        if(!image)return;
        [cache setObject:image forKey:key];
        dispatch_async(dispatch_get_main_queue(),^{
            AvatarMedallion *target=weak;
            if(![target.identifier isEqual:key])return;
            target.art=image;target.needsDisplay=YES;starDissolve(target);
        });
    }];
}
-(void)drawRect:(NSRect)dirty{
    CGFloat d=NSWidth(self.bounds),r=d*.5;
    dot(r,r,r,ink(0x344561));starLine(NSInsetRect(self.bounds,2,2),r-2,gold());
    [NSGraphicsContext saveGraphicsState];
    NSRect frame=NSInsetRect(self.bounds,5,5);
    [[NSBezierPath bezierPathWithOvalInRect:frame] addClip];
    NSGradient *sky=[[NSGradient alloc] initWithStartingColor:ink(0x7c90bd) endingColor:ink(0xf4d7bd)];
    [sky drawInRect:frame angle:90];
    if(_art){
        NSGraphicsContext.currentContext.imageInterpolation=NSImageInterpolationHigh;
        CGFloat side=MIN(_art.size.width,_art.size.height);
        NSRect crop=NSMakeRect((_art.size.width-side)/2,(_art.size.height-side)/2,side,side);
        [_art drawInRect:frame fromRect:crop operation:NSCompositingOperationSourceOver fraction:1 respectFlipped:YES hints:nil];
    }else{
        NSAffineTransform *t=[NSAffineTransform transform];[t translateXBy:d*.22 yBy:d*.22];[t scaleBy:d*.56/24];[t concat];
        starIcon(18,gold());
    }
    [NSGraphicsContext restoreGraphicsState];
}
@end
