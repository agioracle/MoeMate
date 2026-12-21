// Read counters only. No process memory, injection or graphics capture.
#include <mach/mach.h>
#include <mach/mach_time.h>
#include <libproc.h>
#include <sys/resource.h>
#include <stdio.h>
#include <stdlib.h>
#include <unistd.h>
#include <string.h>
int main(int argc,char **argv){
    if(argc!=3)return 2;
    int pid=atoi(argv[1]),delay=atoi(argv[2]);
    if(pid<=1 || delay<0)return 2;
    char name[1024]={0};
    if(!proc_name(pid,name,sizeof name))return 3;
    if(strcmp(name,"MoeMate"))return 4;
    mach_timebase_info_data_t tb;
    mach_timebase_info(&tb);
    double tick=1e-9*tb.numer/tb.denom;
    mach_port_t port=MACH_PORT_NULL;
    kern_return_t err=task_name_for_pid(mach_task_self(),pid,&port);
    printf("seconds,uptime,cpu,gpu,rss,footprint,peak,read,write,fd,gpu_status,threads\n");
    uint64_t start=0;
    do{
        struct rusage_info_v4 r={0};
        if(proc_pid_rusage(pid,RUSAGE_INFO_V4,(rusage_info_t*)&r))return 5;
        if(start && start!=r.ri_proc_start_abstime)return 6;
        start=r.ri_proc_start_abstime;
        task_power_info_v2_data_t power={0};
        mach_msg_type_number_t count=TASK_POWER_INFO_V2_COUNT;
        if(port!=MACH_PORT_NULL)err=task_info(port,TASK_POWER_INFO_V2,(task_info_t)&power,&count);
        uint64_t now=mach_absolute_time();
        int capacity=proc_pidinfo(pid,PROC_PIDLISTFDS,0,NULL,0)+32*(int)sizeof(struct proc_fdinfo);
        if(capacity<=0 || capacity>16*1024*1024)return 7;
        void *fd=malloc(capacity);if(!fd)return 8;
        int bytes=proc_pidinfo(pid,PROC_PIDLISTFDS,0,fd,capacity);free(fd);
        struct proc_taskinfo task={0};proc_pidinfo(pid,PROC_PIDTASKINFO,0,&task,sizeof task);
        printf("%.6f,%.6f,%.9f,%.9f,%llu,%llu,%llu,%llu,%llu,%d,%d,%d\n",
          now*tick,(now-start)*tick,(r.ri_user_time+r.ri_system_time)*tick,
          err==0?power.gpu_energy.task_gpu_utilisation*1e-9:-1.,r.ri_resident_size,r.ri_phys_footprint,
          r.ri_lifetime_max_phys_footprint,r.ri_diskio_bytesread,r.ri_diskio_byteswritten,
          bytes>0?bytes/(int)sizeof(struct proc_fdinfo):-1,err,task.pti_threadnum);
        fflush(stdout);
        if(delay)usleep(delay*1000);
    }while(delay);
    return 0;
}
