// Private parent/child channel. No shared command files or PID-based process control.
#import <sys/socket.h>
#import <unistd.h>
#import <fcntl.h>
enum { PetCapacity=8 };
@interface PetProcess : NSObject
@property(nonatomic,strong) NSTask *task;
@property(nonatomic,strong) NSFileHandle *channel;
@property(nonatomic,copy) NSString *name,*key;
@property(nonatomic) NSInteger number,window;
@property(nonatomic) BOOL ready,closing;
@end
@implementation PetProcess
@end
static NSMutableDictionary<NSNumber *,PetProcess *> *pets;
static NSTimer *petTimer;
static NSInteger petNumber;
static NSString *petError;
static void refreshWindows(void);
static BOOL channelSend(int fd,NSString *message){
    NSData *bytes=[message dataUsingEncoding:NSUTF8StringEncoding];
    return bytes.length<=4096 && send(fd,bytes.bytes,bytes.length,MSG_DONTWAIT)==(ssize_t)bytes.length;
}
static NSString *channelRead(int fd){
    unsigned char bytes[4096];
    ssize_t n=recv(fd,bytes,sizeof(bytes),MSG_DONTWAIT);
    return n>0?[[NSString alloc] initWithBytes:bytes length:n encoding:NSUTF8StringEncoding]:nil;
}
static NSString *argumentAfter(NSString *key){
    NSArray *args=NSProcessInfo.processInfo.arguments;
    NSUInteger i=[args indexOfObject:key];
    return i!=NSNotFound && i+1<args.count?args[i+1]:nil;
}
#include "DanceLink.h"
static void reportWindow(void){
    if(!petNumber || !menuStats[@"format"] || [menuStats[@"busy"] boolValue])return;
    NSString *key=menuStats[@"currentKey"]?:@"demo";
    NSString *name=menuStats[@"currentName"]?:@"Orbit";
    if(name.length>128)name=[name substringWithRange:[name rangeOfComposedCharacterSequencesForRange:NSMakeRange(0,128)]];
    NSData *data=[NSJSONSerialization dataWithJSONObject:@[key,name,@(pet.windowNumber)] options:0 error:nil];
    if(data)channelSend(STDIN_FILENO,[[NSString alloc] initWithData:data encoding:NSUTF8StringEncoding]);
}
static void manageWindows(void){
    BOOL changed=NO;
    for(NSNumber *number in pets.allKeys){
        PetProcess *p=pets[number];
        if(!p.task.running){
            if(!p.ready && !p.closing)petError=tr(@"Window failed");
            [pets removeObjectForKey:number];changed=YES;continue;
        }
        NSString *message;
        while((message=channelRead(p.channel.fileDescriptor))){
            if([message isEqual:@"shown"]){
                if([NSProcessInfo.processInfo.arguments containsObject:@"-desktopTrace"])NSLog(@"PetRevealed %@",number);
                continue;
            }
            NSArray *state=[NSJSONSerialization JSONObjectWithData:[message dataUsingEncoding:NSUTF8StringEncoding] options:0 error:nil];
            if(![state isKindOfClass:NSArray.class] || state.count!=3 ||
                ![state[0] isKindOfClass:NSString.class] || ![state[1] isKindOfClass:NSString.class] || ![state[2] isKindOfClass:NSNumber.class])continue;
            if(!p.ready || ![p.key isEqual:state[0]] || ![p.name isEqual:state[1]])changed=YES;
            p.key=state[0];p.name=state[1];p.window=[state[2] integerValue];p.ready=YES;
        }
    }
    dancePeers=(int)pets.count;
    if(!pets.count){[petTimer invalidate];petTimer=nil;}
    if(changed)refreshWindows();
}
static void beginChild(void){
    pid_t owner=getppid();
    petTimer=[NSTimer scheduledTimerWithTimeInterval:.05 repeats:YES block:^(NSTimer *timer){
        NSString *op=channelRead(STDIN_FILENO);
        if(owner==1 || getppid()!=owner){
            [timer invalidate];latestDance=readDance=nil;
            petNumber=0;shutdown(STDIN_FILENO,SHUT_RDWR);
            queue(@"parentLost");revealPet(NO);
            NSLog(@"ParentLost recovered local window");
        }else if([op isEqual:@"close"]){
            [timer invalidate];queue(@"quit");
        }else if([op hasPrefix:@"dance:"]){
            latestDance=[op substringFromIndex:6];
        }else if([op isEqual:@"show"]){
            revealPet(NO);[NSApp activateIgnoringOtherApps:YES];
            [pet makeKeyAndOrderFront:nil];[pet orderFrontRegardless];
            channelSend(STDIN_FILENO,@"shown");
            if([NSProcessInfo.processInfo.arguments containsObject:@"-desktopTrace"])NSLog(@"PetShown %ld",(long)petNumber);
        }else if([op isEqual:@"testSwitch"] && [NSProcessInfo.processInfo.arguments containsObject:@"-windowChildTest"]){
            queue(@"demo");
        }else if([op isEqual:@"home"]){
            if(stageMode)queue(@"compact");
            queue(@"resetWindow");
        }
    }];
}
static NSPoint windowSpot(NSInteger index){
    NSRect area=(pet.screen?:NSScreen.mainScreen).visibleFrame;
    CGFloat width=NSWidth(pet.frame)+12,height=NSHeight(pet.frame)+8;
    NSInteger cols=MAX(1,floor(NSWidth(area)/width));
    NSInteger rows=MAX(1,floor(NSHeight(area)/height));
    NSInteger n=0;
    for(NSInteger i=0;i<cols*rows;i++){
        NSRect r=NSMakeRect(NSMinX(area)+8+i%cols*width,NSMinY(area)+6+i/cols*height,width-12,height-8);
        if(NSIntersectsRect(r,pet.frame))continue;
        if(++n==index)return r.origin;
    }
    return safeFrame(NSOffsetRect(pet.frame,index*36,index*28)).origin;
}
static void launchWindow(NSString *key,NSString *name){
    if(petNumber || pets.count>=PetCapacity || [menuStats[@"busy"] boolValue])return;
    if(![key isEqual:@"demo"] && (!menuStats[@"portraits"][key] || [menuStats[@"portraits"][key][@"missing"] boolValue]))return;
    for(PetProcess *p in pets.allValues)if(!p.ready && [p.key isEqual:key])return;
    if(!pets)pets=[NSMutableDictionary new];
    NSInteger number=1;
    while(pets[@(number)])number++;
    NSPoint pt=windowSpot(number);
    NSTask *task=[NSTask new];task.executableURL=NSBundle.mainBundle.executableURL;
    NSMutableArray *args=[@[@"-petWindow",@(number).stringValue,@"-windowModel",[key isEqual:@"demo"]?@"demo":[key substringFromIndex:7],
        @"-petX",@((int)pt.x).stringValue,@"-petY",@((int)pt.y).stringValue,
        @"-screen-width",@"420",@"-screen-height",@"600",@"-screen-fullscreen",@"0",@"-logFile",@"-"] mutableCopy];
    NSString *parent=argumentAfter(@"-instance");
    if([parent hasPrefix:@"p11_"] && [NSProcessInfo.processInfo.arguments containsObject:@"-danceTest"])
        args[args.count-1]=[argumentAfter(@"-logFile") stringByAppendingFormat:@".%ld.%d.log",(long)number,arc4random_uniform(1000000)];
    if(parent)[args addObjectsFromArray:@[@"-instance",parent]];
    if([NSProcessInfo.processInfo.arguments containsObject:@"-desktopTrace"]){
        [args addObject:@"-desktopTrace"];
        if([NSProcessInfo.processInfo.arguments containsObject:@"-windowTest"])[args addObject:@"-windowChildTest"];
    }
    task.arguments=args;
    task.standardOutput=NSFileHandle.fileHandleWithNullDevice;
    task.standardError=NSFileHandle.fileHandleWithNullDevice;
    int sockets[2];
    petError=tr(@"Window failed");
    if(socketpair(AF_UNIX,SOCK_DGRAM,0,sockets))return;
    fcntl(sockets[0],F_SETFD,FD_CLOEXEC);
    PetProcess *child=[PetProcess new];
    child.task=task;child.number=number;child.key=key;child.name=name;
    child.channel=[[NSFileHandle alloc] initWithFileDescriptor:sockets[0] closeOnDealloc:YES];
    NSFileHandle *input=[[NSFileHandle alloc] initWithFileDescriptor:sockets[1] closeOnDealloc:YES];
    task.standardInput=input;
    NSError *error=nil;
    BOOL launched=[task launchAndReturnError:&error];
    [input closeFile];
    if(!launched){NSLog(@"Window launch failed: %ld",(long)error.code);return;}
    petError=nil;pets[@(number)]=child;dancePeers=(int)pets.count;
    if(!petTimer)petTimer=[NSTimer scheduledTimerWithTimeInterval:1.5 repeats:YES block:^(NSTimer *timer){manageWindows();}];
}
static void windowCommand(NSString *action){
    NSArray *parts=[action componentsSeparatedByString:@":"];
    if(parts.count!=3 || petNumber)return;
    PetProcess *p=pets[@([parts[2] integerValue])];
    if(!p || p.closing)return;
    if(!channelSend(p.channel.fileDescriptor,parts[1])){petError=tr(@"Window failed");return;}
    if([parts[1] isEqual:@"close"])p.closing=YES;
}
static void endWindows(void){
    [petTimer invalidate];petTimer=nil;
    for(PetProcess *p in pets.allValues)channelSend(p.channel.fileDescriptor,@"close");
    pets=nil;petError=nil;petNumber=dancePeers=0;latestDance=readDance=nil;allowedApps=nil;
}
