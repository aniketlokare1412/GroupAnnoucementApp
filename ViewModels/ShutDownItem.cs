using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using GroupAnnouncementApp.Helpers;
using GroupAnnouncementApp.Models;

namespace GroupAnnouncementApp.ViewModels;

// One row of the "Cancel Shut Downs" screen: a DTC, an AB Switch or a Feeder that has a planned Shut Down.
// Cancelling an AB Switch or a Feeder cancels the planned Shut Down of every DTC in it.
public sealed class ShutDownItem
{
    public string Title { get; private set; } = string.Empty;

    // "Tue 20 Oct 2026, 10:00 AM to 05:00 PM" (or "Different times" for a group of DTCs)
    public string WhenText { get; private set; } = string.Empty;

    // DTC: "Feeder: X - members see it now". AB Switch / Feeder: "3 of 5 DTCs have a Shut Down".
    public string DetailText { get; private set; } = string.Empty;

    // The DTCs (with a planned Shut Down) this row cancels.
    public List<string> GroupIds { get; private set; } = new List<string>();

    public string CancelLabel
    {
        get { return "Cancel the Shut Down of " + Title; }
    }

    public ICommand? CancelCommand { get; private set; }

    public static string RangeText(Outage outage)
    {
        DateTimeOffset start = DateTimeOffset.FromUnixTimeMilliseconds(outage.StartMs).ToLocalTime();
        DateTimeOffset end = DateTimeOffset.FromUnixTimeMilliseconds(outage.EndMs).ToLocalTime();
        return start.ToString("ddd dd MMM yyyy, hh:mm tt") + " to " + end.ToString("hh:mm tt");
    }

    public static ShutDownItem ForDtc(Outage outage, string dtcName, string feederText, Func<ShutDownItem, Task> onCancel)
    {
        DateTimeOffset publish = DateTimeOffset.FromUnixTimeMilliseconds(outage.PublishAtMs).ToLocalTime();
        string shown = OutageText.IsShownAt(outage, DateTimeOffset.UtcNow)
            ? "members see it now"
            : "members see it from " + publish.ToString("ddd dd MMM, hh:mm tt");

        ShutDownItem item = new ShutDownItem();
        item.Title = dtcName;
        item.WhenText = RangeText(outage);
        item.DetailText = (feederText.Length > 0 ? feederText + " - " : string.Empty) + shown;
        item.GroupIds = new List<string> { outage.GroupId };
        item.CancelCommand = new AsyncRelayCommand(() => onCancel(item));
        return item;
    }

    public static ShutDownItem ForGroup(string title, int planned, int total, string whenText, string extra, List<string> groupIds, Func<ShutDownItem, Task> onCancel)
    {
        ShutDownItem item = new ShutDownItem();
        item.Title = title;
        item.WhenText = whenText;
        string counts = planned == total || total == 0
            ? CommunityText.Count(planned, "DTC", "DTCs") + " with a Shut Down"
            : planned + " of " + CommunityText.Count(total, "DTC", "DTCs") + " have a Shut Down";
        item.DetailText = (extra.Length > 0 ? extra + " - " : string.Empty) + counts;
        item.GroupIds = groupIds;
        item.CancelCommand = new AsyncRelayCommand(() => onCancel(item));
        return item;
    }
}
