namespace InMyAbsence.Core;

// Display-only history of signed, acknowledged events. The existing ledger and
// outbox remain the authority for check-in/release decisions.
public sealed record CheckInReceipt(long ObservedAt,long ReceiptAt,string Source);
public static class CheckInHistory
{
    public const int MaxEntries=1000;
    public static bool Valid(CheckInReceipt? item)=>item is not null&&item.ObservedAt>0&&item.ReceiptAt>=item.ObservedAt&&
        item.ReceiptAt<=DateTimeOffset.MaxValue.ToUnixTimeMilliseconds()&&item.Source is PreviewRules.Manual or PreviewRules.Unlock;

    public static List<CheckInReceipt> Remember(IEnumerable<CheckInReceipt>? history,int accepted,long observed,long receipt,string source)
    {
        var items=(history??[]).Where(Valid).ToList();
        // On older installs, only the last signed receipt was retained.
        // A retry or arm/status receipt for the same observation must not add a row.
        var last=new CheckInReceipt(observed,receipt,source);
        if(accepted>0&&Valid(last)&&!items.Any(x=>x.ObservedAt==observed))items.Add(last);
        return items.GroupBy(x=>x.ObservedAt).Select(g=>g.First())
            .OrderByDescending(x=>x.ObservedAt).Take(MaxEntries).ToList();
    }
}
