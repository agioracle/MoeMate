#import <Cocoa/Cocoa.h>
#include "SystemTools.h"
#include <assert.h>
static void finish(void *job){assert(job);for(int i=0;i<1000 && MMSystemPoll(job)==-1;i++)usleep(10000);assert(MMSystemPoll(job)==0);MMSystemRelease(job);}
int main(){@autoreleasepool{
 NSString *root=[NSTemporaryDirectory() stringByAppendingPathComponent:NSUUID.UUID.UUIDString];
 [NSFileManager.defaultManager createDirectoryAtPath:root withIntermediateDirectories:YES attributes:nil error:nil];
 NSString *input=[root stringByAppendingPathComponent:@"input.txt"],*wav=[root stringByAppendingPathComponent:@"speech.wav"],*converted=[root stringByAppendingPathComponent:@"converted.wav"];
 [@"Hello from MoeMate. Unicode: café." writeToFile:input atomically:YES encoding:NSUTF8StringEncoding error:nil];
 finish(MMSystemStart(0,input.UTF8String,wav.UTF8String,"Samantha"));
 assert([NSFileManager.defaultManager attributesOfItemAtPath:wav error:nil].fileSize>44);
 finish(MMSystemStart(1,wav.UTF8String,converted.UTF8String,NULL));
 assert([NSFileManager.defaultManager attributesOfItemAtPath:converted error:nil].fileSize>44);
 assert(!MMSystemStart(2,input.UTF8String,wav.UTF8String,"Samantha"));
 assert(!MMSystemStart(0,input.UTF8String,wav.UTF8String,"UnapprovedVoice"));
 NSMutableString *longText=[NSMutableString new];for(int i=0;i<10000;i++)[longText appendString:@"This is a cancellation test. "];
 [longText writeToFile:input atomically:YES encoding:NSUTF8StringEncoding error:nil];
 void *job=MMSystemStart(0,input.UTF8String,wav.UTF8String,"Samantha");assert(job);MMSystemCancel(job);MMSystemRelease(job);
 [NSFileManager.defaultManager removeItemAtPath:root error:nil];
 puts("PASS native system speech, Unicode, conversion, fixed tool/voice rejection and cancellation");
}}
