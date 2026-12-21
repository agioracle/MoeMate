// Sample only Metal clients owned by the supplied player. Counters may not exist on all machines.
#import <Foundation/Foundation.h>
#import <IOKit/IOKitLib.h>
#import <libproc.h>
#import <mach/mach_time.h>
#import <unistd.h>
#import <sys/resource.h>
static io_object_t device(int pid) {
    io_iterator_t iter=0;
    NSString *prefix=[NSString stringWithFormat:@"pid %d, ",pid];
    if(IORegistryCreateIterator(kIOMainPortDefault,kIOServicePlane,kIORegistryIterateRecursively,&iter))return 0;
    io_object_t entry;
    while((entry=IOIteratorNext(iter))){
        if(IOObjectConformsTo(entry,"AGXDeviceUserClient")){
            NSString *owner=CFBridgingRelease(IORegistryEntryCreateCFProperty(entry,CFSTR("IOUserClientCreator"),0,0));
            if([owner hasPrefix:prefix]){
                NSArray *stats=CFBridgingRelease(IORegistryEntryCreateCFProperty(entry,CFSTR("AppUsage"),0,0));
                for(NSDictionary *stat in stats)if([stat[@"API"] isEqual:@"Metal"]){
                    IOObjectRelease(iter);return entry;
                }
            }
        }
        IOObjectRelease(entry);
    }
    IOObjectRelease(iter);return 0;
}
int main(int argc,char **argv){@autoreleasepool{
    if(argc!=4)return 2;
    int pid=atoi(argv[1]),delay=atoi(argv[2]),seconds=atoi(argv[3]);
    char name[256]={};
    if(delay<1 || delay>60000 || !proc_name(pid,name,sizeof name) ||
       (strcmp(name,"MoeMate")))return 3;
    mach_timebase_info_data_t tb;mach_timebase_info(&tb);
    double tick=1e-9*tb.numer/tb.denom;
    double start=mach_absolute_time()*tick;
    io_object_t dev=device(pid);
    if(!dev){fprintf(stderr,"No per-process AGX Metal client\n");return 4;}
    unsigned long long last=0;int changes=0;
    puts("seconds,cpu,gpu_ns,submitted_ns,submissions,rss,footprint,peak,fd");
    double next=start;
    while(1){@autoreleasepool{
        NSArray *stats=CFBridgingRelease(IORegistryEntryCreateCFProperty(dev,CFSTR("AppUsage"),0,0));
        unsigned long long gpu=0,stamp=0;
        for(NSDictionary *stat in stats)if([stat[@"API"] isEqual:@"Metal"]){
            gpu+=[stat[@"accumulatedGPUTime"] unsignedLongLongValue];
            stamp=MAX(stamp,[stat[@"lastSubmittedTime"] unsignedLongLongValue]);
        }
        if(last && stamp!=last)changes++;
        last=stamp;
        double now=mach_absolute_time()*tick;
        if(now>=next || now-start>=seconds){
            struct rusage_info_v4 r={0};
            if(!stamp || proc_pid_rusage(pid,RUSAGE_INFO_V4,(rusage_info_t*)&r))break;
            struct proc_fdinfo fd[1024];
            int bytes=proc_pidinfo(pid,PROC_PIDLISTFDS,0,fd,sizeof fd);
            printf("%.6f,%.9f,%llu,%llu,%d,%llu,%llu,%llu,%d\n",now,(r.ri_user_time+r.ri_system_time)*tick,
              gpu,stamp,changes,r.ri_resident_size,r.ri_phys_footprint,r.ri_lifetime_max_phys_footprint,
              bytes>0?bytes/(int)sizeof(struct proc_fdinfo):-1);
            fflush(stdout);next=now+1;
        }
        if(now-start>=seconds)break;
        usleep(delay*1000);
    }}
    IOObjectRelease(dev);
    return 0;
}}
