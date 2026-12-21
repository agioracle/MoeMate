using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
namespace MoeMate.Desktop {
    // Only called from a worker; cancellation also signals the child immediately.
    internal static class MacSystemJob {
        [DllImport("MoeDesktop")]static extern IntPtr MMSystemStart(int kind,string input,string output,string voice);
        [DllImport("MoeDesktop")]static extern int MMSystemPoll(IntPtr job);
        [DllImport("MoeDesktop")]static extern void MMSystemCancel(IntPtr job);
        [DllImport("MoeDesktop")]static extern void MMSystemRelease(IntPtr job);
        internal static void Run(int kind,string input,string output,string voice,int timeout,long limit,CancellationToken token){
            token.ThrowIfCancellationRequested();
            IntPtr job=MMSystemStart(kind,input,output,voice);
            if(job==IntPtr.Zero)throw new IOException("System audio tool unavailable");
            try{
                using(var stop=token.Register(()=>MMSystemCancel(job))){
                    var clock=Stopwatch.StartNew();
                    while(true){
                        token.ThrowIfCancellationRequested();
                        if(clock.ElapsedMilliseconds>timeout)throw new IOException("System audio tool timed out");
                        if(File.Exists(output) && new FileInfo(output).Length>limit)throw new IOException("Audio exceeds the limit");
                        int result=MMSystemPoll(job);
                        if(result!=-1){if(result!=0)throw new IOException("System audio tool failed");break;}
                        token.WaitHandle.WaitOne(20);
                    }
                    token.ThrowIfCancellationRequested();
                    var completed=new FileInfo(output);
                    if(!completed.Exists || completed.Length>limit)throw new IOException("Audio output unavailable or exceeds the limit");
                }
            }finally{MMSystemRelease(job);}
        }
    }
}
