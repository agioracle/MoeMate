// Audio-only path. No playback, input device, recording or system output changes.
#import <CoreAudio/AudioHardwareTapping.h>
#import <CoreAudio/CATapDescription.h>
#import <stdatomic.h>
#import <mach/mach_time.h>
typedef struct {
    _Atomic(unsigned int) peak,hits,packets;
    _Atomic(uint64_t) last,onset;
    double secondsPerTick;
    float envelope;
} MMTapStats;
static MMTapStats tapStats;
static AudioDeviceID tapAggregate,tapOutput;
static AudioObjectID tapObject;
static AudioDeviceIOProcID tapCallback;
static int tapState;
static OSStatus measureTap(AudioObjectID device,const AudioTimeStamp *now,const AudioBufferList *in,
                           const AudioTimeStamp *input,AudioBufferList *out,const AudioTimeStamp *output,void *ctx){
    if(!in)return noErr;
    MMTapStats *s=ctx;
    float peak=0;double power=0;size_t count=0;
    for(UInt32 i=0;i<in->mNumberBuffers;i++){
        const AudioBuffer *b=&in->mBuffers[i];
        if(!b->mData)continue;
        const float *samples=b->mData;
        size_t n=b->mDataByteSize/sizeof(float);count+=n;
        for(size_t j=0;j<n;j++){
            float v=samples[j];
            peak=fmaxf(peak,fabsf(v));power+=v*v;
        }
    }
    if(!count)return noErr;
    uint64_t ticks=mach_absolute_time();
    unsigned int value=(unsigned int)(fminf(peak,1)*1000000),previous=atomic_load(&s->peak);
    while(previous<value && !atomic_compare_exchange_weak(&s->peak,&previous,value)){}
    float rms=sqrt(power/count);
    if(rms>fmaxf(.002f,2.1f*s->envelope) && peak>.005f && (ticks-atomic_load(&s->onset))*s->secondsPerTick>.215){
        atomic_store(&s->onset,ticks);atomic_fetch_add(&s->hits,1);
    }
    s->envelope+=.08f*(rms-s->envelope);
    atomic_store(&s->last,ticks);atomic_fetch_add(&s->packets,1);
    return noErr;
}
static void closeTap(void) API_AVAILABLE(macos(14.2)){
    if(tapCallback){
        AudioDeviceStop(tapAggregate,tapCallback);
        AudioDeviceDestroyIOProcID(tapAggregate,tapCallback);
        tapCallback=NULL;
    }
    if(tapAggregate)AudioHardwareDestroyAggregateDevice(tapAggregate);
    if(tapObject)AudioHardwareDestroyProcessTap(tapObject);
    tapAggregate=tapObject=0;
    memset(&tapStats,0,sizeof(tapStats));
}
static OSStatus openTap(void) API_AVAILABLE(macos(14.2)){
    pid_t pid=getpid();
    AudioObjectID me=0;
    AudioObjectPropertyAddress key={kAudioHardwarePropertyTranslatePIDToProcessObject,kAudioObjectPropertyScopeGlobal,kAudioObjectPropertyElementMain};
    UInt32 size=sizeof(me);
    OSStatus err=AudioObjectGetPropertyData(kAudioObjectSystemObject,&key,sizeof(pid),&pid,&size,&me);
    if(err || !me)return err?:-1;
    CATapDescription *spec=[[CATapDescription alloc] initStereoGlobalTapButExcludeProcesses:@[@(me)]];
    spec.name=@"MoeMate · Beat detector";spec.privateTap=YES;spec.muteBehavior=CATapUnmuted;
    spec.UUID=NSUUID.UUID;
    err=AudioHardwareCreateProcessTap(spec,&tapObject);
    if(err)return err;
    key.mSelector=kAudioTapPropertyFormat;
    AudioStreamBasicDescription format={0};size=sizeof(format);
    err=AudioObjectGetPropertyData(tapObject,&key,0,NULL,&size,&format);
    if(err || format.mFormatID!=kAudioFormatLinearPCM || !(format.mFormatFlags&kAudioFormatFlagIsFloat) || format.mBitsPerChannel!=32)return err?:-2;
    NSDictionary *options=@{
        @kAudioAggregateDeviceNameKey:@"MoeMate · Analysis",
        @kAudioAggregateDeviceUIDKey:NSUUID.UUID.UUIDString,
        @kAudioAggregateDeviceIsPrivateKey:@YES,
        @kAudioAggregateDeviceTapAutoStartKey:@YES,
        @kAudioAggregateDeviceTapListKey:@[@{@kAudioSubTapUIDKey:spec.UUID.UUIDString,@kAudioSubTapDriftCompensationKey:@YES}]
    };
    err=AudioHardwareCreateAggregateDevice((__bridge CFDictionaryRef)options,&tapAggregate);
    if(err)return err;
    mach_timebase_info_data_t info;
    mach_timebase_info(&info);tapStats.secondsPerTick=(double)info.numer/info.denom*1e-9;
    err=AudioDeviceCreateIOProcID(tapAggregate,measureTap,&tapStats,&tapCallback);
    return err?err:AudioDeviceStart(tapAggregate,tapCallback);
}
static int readTap(float *v){
    uint64_t ticks=mach_absolute_time();
    v[0]=atomic_exchange(&tapStats.peak,0)*.000001f;
    v[1]=atomic_load(&tapStats.hits);
    v[2]=(ticks-atomic_load(&tapStats.onset))*tapStats.secondsPerTick;
    v[3]=atomic_load(&tapStats.packets);
    v[4]=(ticks-atomic_load(&tapStats.last))*tapStats.secondsPerTick;
    return tapState;
}
