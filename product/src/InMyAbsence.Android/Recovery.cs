using InMyAbsence.Core;
using Task=System.Threading.Tasks.Task;

namespace InMyAbsence.AndroidApp;
internal static class Recovery
{
    internal static bool IsTransient(Exception e)=>e is HttpRequestException or TaskCanceledException ||
        e is ProbeFailure p&&RecoveryRules.TransientStatus(p.Message);
    internal static async Task<T> Run<T>(Func<Task<T>> action,Func<Exception,bool> retry,Action? onRetry=null)
    {
        for(int attempt=1;;attempt++)
        {
            try{return await action();}
            catch(Exception e) when(attempt<RecoveryRules.MaxImmediateAttempts&&retry(e))
            {onRetry?.Invoke();await Task.Delay(RecoveryRules.DelayMs(attempt));}
        }
    }
    internal static Task Run(Func<Task> action,Func<Exception,bool> retry,Action? onRetry=null)=>
        Run<bool>(async()=>{await action();return true;},retry,onRetry);
}
