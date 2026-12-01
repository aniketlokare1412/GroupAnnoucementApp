using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using GroupAnnouncementApp.Helpers;
using GroupAnnouncementApp.Models;

namespace GroupAnnouncementApp.ViewModels;

// One row of the "Cancel Shut Downs" screen: a DTC that has a planned Shut Down.
public sealed class ShutDownItem
{
    public string GroupId { get; private set; } = string.Empty;

    public string DtcName { get; private set; } = string.Empty;

    // "Tue 20 Oct 2026, 10:00 AM to 05:00 PM"
    public string WhenText { get; private set; } = string.Empty;

    // "Members see it now" or "Members see it from Mon 19 Oct, 08:00 AM"
    public string ShownText { get; private set; } = string.Empty;

    public string CancelLabel
    {
        get { return "Cancel the Shut Down of " + DtcName; }
    }

    public ICommand? CancelCommand { get; private set; }

    public static ShutDownItem From(Outage outage, string dtcName, Func<ShutDownItem, Task> onCancel)
    {
        ShutDownItem item = new ShutDownItem();
        item.GroupId = outage.GroupId;
        item.DtcName = dtcName;

        DateTimeOffset start = DateTimeOffset.FromUnixTimeMilliseconds(outage.StartMs).ToLocalTime();
        DateTimeOffset end = DateTimeOffset.FromUnixTimeMilliseconds(outage.EndMs).ToLocalTime();
        DateTimeOffset publish = DateTimeOffset.FromUnixTimeMilliseconds(outage.PublishAtMs).ToLocalTime();

        item.WhenText = start.ToString("ddd dd MMM yyyy, hh:mm tt") + " to " + end.ToString("hh:mm tt");
        item.ShownText = OutageText.IsShownAt(outage, DateTimeOffset.UtcNow)
            ? "Members see it now"
            : "Members see it from " + publish.ToString("ddd dd MMM, hh:mm tt");

        item.CancelCommand = new AsyncRelayCommand(() => onCancel(item));
        return item;
    }
}
