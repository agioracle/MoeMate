using System;
using System.Threading.Tasks;
using UniGLTF;
using UnityEngine;

namespace MoeMate.Vrm
{
    // UniGLTF also supports a fully synchronous caller. Coalesce its optional yields
    // while keeping parsing on workers and a bounded slice of main-thread work.
    sealed class ImportBudget : IAwaitCaller
    {
        readonly RuntimeOnlyAwaitCaller scheduler=new RuntimeOnlyAwaitCaller();
        readonly double slice;
        int frame=-1;
        double start;
        public ImportBudget(double milliseconds=6){slice=milliseconds/1000;}
        public Task NextFrame()
        {
            int current=Time.frameCount;
            double now=Time.realtimeSinceStartupAsDouble;
            if(current!=frame){frame=current;start=now;}
            return now-start>=slice?scheduler.NextFrame():Task.CompletedTask;
        }
        public Task NextFrameIfTimedOut()=>NextFrame();
        // A worker copying one blend-shape array often finishes in microseconds.
        // Give it at most 1 ms within the slice to avoid a whole frame per array.
        public async Task Run(Action action)
        {
            await NextFrame();
            var work=scheduler.Run(action);
            if(!work.IsCompleted && Time.realtimeSinceStartupAsDouble-start<slice-.001){
                try{work.Wait(1);}
                catch(AggregateException){ /* await below preserves the original exception */ }
            }
            await work;
        }
        public Task<T> Run<T>(Func<T> action)=>scheduler.Run(action);
    }
}
