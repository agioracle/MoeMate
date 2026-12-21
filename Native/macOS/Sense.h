#import <ScreenCaptureKit/ScreenCaptureKit.h>
#import <CoreAudio/CoreAudio.h>
#import <CoreMedia/CoreMedia.h>
#import <CoreVideo/CoreVideo.h>

#include "Tap.h"

// A stream owns its metrics. Detached streams cannot publish into later sessions.
API_AVAILABLE(macos(13.0))
@interface MMSense : NSObject<SCStreamOutput,SCStreamDelegate>{
@public float peak,average,red,green,blue;
    double lastHit,lastPacket,lastColor;
    int packets,hits,state;
    BOOL cancelled;
    AudioDeviceID output;
    CGDirectDisplayID display;
}
@property(nonatomic,strong) SCStream *stream;
@end
@implementation MMSense
-(void)stream:(SCStream *)stream didStopWithError:(NSError *)error {
    @synchronized(self){state=-2;}
}
-(void)stream:(SCStream *)stream didOutputSampleBuffer:(CMSampleBufferRef)sample ofType:(SCStreamOutputType)type {
    if(!CMSampleBufferDataIsReady(sample))return;
    double now=CACurrentMediaTime();
    if(type==SCStreamOutputTypeAudio){
        const AudioStreamBasicDescription *fmt=CMAudioFormatDescriptionGetStreamBasicDescription(CMSampleBufferGetFormatDescription(sample));
        if(!fmt || fmt->mFormatID!=kAudioFormatLinearPCM || !(fmt->mFormatFlags&kAudioFormatFlagIsFloat) || fmt->mBitsPerChannel!=32)return;
        struct {AudioBufferList buffers;AudioBuffer extra;} storage={0};
        CMBlockBufferRef memory=NULL;
        if(CMSampleBufferGetAudioBufferListWithRetainedBlockBuffer(sample,NULL,&storage.buffers,sizeof(storage),NULL,NULL,0,&memory))return;
        float maximum=0;double energy=0;int total=0;
        for(UInt32 ch=0;ch<storage.buffers.mNumberBuffers;ch++){
            AudioBuffer b=storage.buffers.mBuffers[ch];
            const float *data=b.mData;
            if(!data)continue;
            int n=b.mDataByteSize/sizeof(float);total+=n;
            for(int j=0;j<n;j++){float v=data[j];maximum=fmaxf(maximum,fabsf(v));energy+=v*v;}
        }
        if(memory)CFRelease(memory);
        float rms=sqrt(energy/MAX(total,1));
        @synchronized(self){
            if(cancelled)return;
            if(rms>fmaxf(.002f,average*2.1f) && maximum>.005f && now-lastHit>.215){
                lastHit=now;hits++;
            }
            average+=.08f*(rms-average);
            peak=fmaxf(peak,maximum);packets++;lastPacket=now;
        }
    }else if(type==SCStreamOutputTypeScreen){
        CVPixelBufferRef image=CMSampleBufferGetImageBuffer(sample);
        if(!image || CVPixelBufferGetPixelFormatType(image)!=kCVPixelFormatType_32BGRA ||
           CVPixelBufferLockBaseAddress(image,kCVPixelBufferLock_ReadOnly)!=kCVReturnSuccess)return;
        const uint8_t *data=CVPixelBufferGetBaseAddress(image);
        size_t stride=CVPixelBufferGetBytesPerRow(image);
        double r=0,g=0,b=0,count=0;
        if(data)for(size_t y=0;y<CVPixelBufferGetHeight(image);y+=2)
            for(size_t x=0;x<CVPixelBufferGetWidth(image);x+=2){
                const uint8_t *p=data+y*stride+x*4;
                b+=p[0];g+=p[1];r+=p[2];count+=255;
            }
        CVPixelBufferUnlockBaseAddress(image,kCVPixelBufferLock_ReadOnly);
        @synchronized(self){if(!cancelled && count>0){red=r/count;green=g/count;blue=b/count;lastColor=now;}}
    }
}
@end

static MMSense *sensor API_AVAILABLE(macos(13.0));
static AudioDeviceID currentOutput(void){
    AudioDeviceID device=0;
    AudioObjectPropertyAddress key={kAudioHardwarePropertyDefaultOutputDevice,kAudioObjectPropertyScopeGlobal,kAudioObjectPropertyElementMain};
    UInt32 size=sizeof(device);
    AudioObjectGetPropertyData(kAudioObjectSystemObject,&key,0,NULL,&size,&device);
    return device;
}
static NSWindow *sampleCard;
static int screenFlags;
void MMSenseStart(int requested){
    BOOL force=requested&8;
    int flags=requested&7;
    if(@available(macOS 14.2,*)){
        BOOL reuse=(flags&1) && tapState==2 && !force && tapOutput==currentOutput();
        if(!reuse){closeTap();tapState=0;}
        if(reuse)flags&=~1;
        if(flags&1){
            flags&=~1;
            tapOutput=currentOutput();
            OSStatus result=openTap();
            if(result){closeTap();tapState=-1;NSLog(@"MoeMate audio-only start error %d",(int)result);}
            else tapState=2;
        }
    }
    if(@available(macOS 13,*)){
        mainCall(^{
            if(screenFlags==flags && !force)return;
            screenFlags=flags;
            [sampleCard orderOut:nil];sampleCard=nil;
            MMSense *old=sensor;sensor=nil;
            if(old){
                @synchronized(old){old->cancelled=YES;}
                [old.stream stopCaptureWithCompletionHandler:nil];
                old.stream=nil;
            }
            if(!flags)return;
            MMSense *s=sensor=[MMSense new];
            s->state=1;s->output=currentOutput();
            s->display=[(pet.screen?:NSScreen.mainScreen).deviceDescription[@"NSScreenNumber"] unsignedIntValue];
            BOOL card=(flags&4) && [NSProcessInfo.processInfo.arguments containsObject:@"-desktopTrace"];
            void (^ready)(SCShareableContent *,NSError *)=^(SCShareableContent *content,NSError *error){
                dispatch_async(dispatch_get_main_queue(),^{
                    if(sensor!=s)return;
                    if(error || (!card && !content.displays.count)){NSLog(@"MoeMate ScreenCaptureKit status %ld",(long)error.code);s->state=-1;return;}
                    SCDisplay *display=content.displays.firstObject;
                    for(SCDisplay *candidate in content.displays)if(candidate.displayID==s->display)display=candidate;
                    NSMutableArray *omit=[NSMutableArray new];
                    for(SCRunningApplication *app in content.applications)if(app.processID==getpid())[omit addObject:app];
                    SCContentFilter *filter=nil;
                    if(card){
                        for(SCWindow *window in content.windows)
                            if(sampleCard && window.windowID==sampleCard.windowNumber)
                                filter=[[SCContentFilter alloc] initWithDesktopIndependentWindow:window];
                        if(!filter){s->state=-2;return;}
                    }else filter=[[SCContentFilter alloc] initWithDisplay:display excludingApplications:omit exceptingWindows:@[]];
                    SCStreamConfiguration *settings=[SCStreamConfiguration new];
                    settings.capturesAudio=(flags&1)!=0;settings.excludesCurrentProcessAudio=YES;
                    settings.sampleRate=48000;settings.channelCount=2;settings.showsCursor=NO;
                    settings.width=160;settings.height=90;settings.minimumFrameInterval=CMTimeMake(1,10);
                    settings.pixelFormat=kCVPixelFormatType_32BGRA;settings.queueDepth=3;
                    SCStream *stream=[[SCStream alloc] initWithFilter:filter configuration:settings delegate:s];
                    s.stream=stream;
                    dispatch_queue_t q=dispatch_queue_create("org.moemate.sense",DISPATCH_QUEUE_SERIAL);
                    if(((flags&1) && ![stream addStreamOutput:s type:SCStreamOutputTypeAudio sampleHandlerQueue:q error:NULL]) ||
                       ((flags&2) && ![stream addStreamOutput:s type:SCStreamOutputTypeScreen sampleHandlerQueue:q error:NULL])){
                        s->state=-2;s.stream=nil;return;
                    }
                    [stream startCaptureWithCompletionHandler:^(NSError *err){
                        dispatch_async(dispatch_get_main_queue(),^{
                            if(sensor!=s){[stream stopCaptureWithCompletionHandler:nil];return;}
                            @synchronized(s){s->state=err?-2:2;}
                        });
                    }];
                });
            };
            if(card){
                if(@available(macOS 14.4,*)){
                    // QA exercises the real color pipeline using only this process's own test surface.
                    sampleCard=[[NSWindow alloc] initWithContentRect:NSMakeRect(40,100,320,180) styleMask:NSWindowStyleMaskBorderless backing:NSBackingStoreBuffered defer:NO];
                    sampleCard.ignoresMouseEvents=YES;sampleCard.hasShadow=NO;
                    sampleCard.backgroundColor=NSColor.systemBlueColor;
                    [sampleCard orderFrontRegardless];
                    [SCShareableContent getCurrentProcessShareableContentWithCompletionHandler:ready];
                    dispatch_after(dispatch_time(DISPATCH_TIME_NOW,2*NSEC_PER_SEC),dispatch_get_main_queue(),^{
                        if(sensor==s)sampleCard.backgroundColor=NSColor.systemRedColor;
                    });
                }else s->state=-4;
            }else [SCShareableContent getShareableContentExcludingDesktopWindows:NO onScreenWindowsOnly:YES completionHandler:ready];
        });
    }
}
int MMSenseRead(float *v,int check){
    if(@available(macOS 13,*)){
        MMSense *s=sensor;
        if(tapState && check && tapOutput!=currentOutput())return -3;
        if(!s){v[9]=0;return tapState?readTap(v):0;}
        if(check && (screenFlags&1) && s->output!=currentOutput())return -3;
        if(check && (screenFlags&2) && s->display!=[(pet.screen?:NSScreen.mainScreen).deviceDescription[@"NSScreenNumber"] unsignedIntValue])return -3;
        @synchronized(s){
            double now=CACurrentMediaTime();
            v[0]=s->peak;s->peak=0;
            v[1]=s->hits;v[2]=now-s->lastHit;v[3]=s->packets;v[4]=now-s->lastPacket;
            v[9]=s->state;v[5]=s->red;v[6]=s->green;v[7]=s->blue;v[8]=now-s->lastColor;
            return tapState?readTap(v):s->state;
        }
    }
    return -4;
}
