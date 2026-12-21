using System.Threading;
using System.Threading.Tasks;
namespace MoeMate.Desktop {
    // Provider cancellation is cooperative. The UI's deadline must not depend on it.
    internal static class DialogueDeadline {
        public static async Task<T> Await<T>(Task<T> operation,CancellationToken token){
            var cancelled=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            using(var stop=token.Register(()=>cancelled.TrySetResult(true))){
                if(await Task.WhenAny(operation,cancelled.Task)!=operation){
                    // Observe a late provider failure without logging provider data.
                    _=operation.ContinueWith(t=>{var ignored=t.Exception;},CancellationToken.None,TaskContinuationOptions.OnlyOnFaulted,TaskScheduler.Default);
                    throw new System.OperationCanceledException(token);
                }
                token.ThrowIfCancellationRequested();
                return await operation;
            }
        }
    }
}
