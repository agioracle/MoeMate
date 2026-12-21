// Fixed-purpose system jobs. No shell or arbitrary executable is accepted.
#import <Foundation/Foundation.h>
#include <signal.h>
#include <unistd.h>
void *MMSystemStart(int kind,const char *input,const char *output,const char *voice){
    @autoreleasepool {@try {
        NSString *src=input?@(input):nil,*dst=output?@(output):nil;
        if(!src.isAbsolutePath || !dst.isAbsolutePath || [src isEqual:dst])return NULL;
        NSTask *task=[NSTask new];
        if(kind==0){
            NSString *name=voice?@(voice):@"";
            if(![@[@"Samantha",@"Kyoko",@"Tingting",@"Yuna",@"Thomas",@"Anna"] containsObject:name])return NULL;
            task.executableURL=[NSURL fileURLWithPath:@"/usr/bin/say"];
            task.arguments=@[@"-v",name,@"-o",dst,@"--data-format=LEI16@22050",@"-f",src];
        }else if(kind==1){
            task.executableURL=[NSURL fileURLWithPath:@"/usr/bin/afconvert"];
            task.arguments=@[@"-f",@"WAVE",@"-d",@"LEI16@48000",src,dst];
        }else return NULL;
        task.standardInput=NSFileHandle.fileHandleWithNullDevice;
        task.standardOutput=NSFileHandle.fileHandleWithNullDevice;
        task.standardError=NSFileHandle.fileHandleWithNullDevice;
        NSError *error=nil;
        if(![task launchAndReturnError:&error])return NULL;
        return (__bridge_retained void*)task;
    }@catch(NSException *error){return NULL;}}
}
int MMSystemPoll(void *job){
    if(!job)return 255;
    @autoreleasepool {@try{NSTask *task=(__bridge NSTask*)job;return task.running?-1:task.terminationStatus;}@catch(NSException *error){return 255;}}
}
void MMSystemCancel(void *job){
    if(!job)return;
    @autoreleasepool {@try{NSTask *task=(__bridge NSTask*)job;if(task.running)kill(task.processIdentifier,SIGTERM);}@catch(NSException *error){}}
}
void MMSystemRelease(void *job){
    if(!job)return;
    @autoreleasepool {@try{
        NSTask *task=(__bridge_transfer NSTask*)job;
        if(task.running){
            kill(task.processIdentifier,SIGTERM);
            for(int i=0;i<20 && task.running;i++)usleep(10000);
            if(task.running)kill(task.processIdentifier,SIGKILL);
        }
        [task waitUntilExit];
    }@catch(NSException *error){}}
}
