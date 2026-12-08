using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GroupAnnouncementApp.Helpers;
using GroupAnnouncementApp.Models;
using GroupAnnouncementApp.Services.Interfaces;

namespace GroupAnnouncementApp.ViewModels;

// Admin: the planned Shut Downs in one place, by DTC, by AB Switch or by Feeder. Only the DTCs, AB Switches and Feeders that
// have a planned Shut Down are listed. Cancelling an AB Switch or a Feeder cancels the Shut Down of every DTC in it.
public partial class ShutDownsViewModel : BaseViewModel
{
    private readonly INavigationService _navigation;
    private readonly ISessionService _session;
    private readonly IOutageService _outages;
    private readonly IGroupAdminService _groups;
    private readonly ICommunityService _communities;
    private readonly IDialogService _dialogs;
    private readonly IToastService _toasts;

    private bool _hasLoaded;
    private int _mode;
    private List<Outage> _planned = new List<Outage>();
    private Dictionary<string, string> _names = new Dictionary<string, string>();
    private Dictionary<string, string> _feederMap = new Dictionary<string, string>();
    private CommunityDirectory? _directory;

    public ObservableCollection<ShutDownItem> Items { get; } = new ObservableCollection<ShutDownItem>();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDtcsOff))]
    private bool _isDtcsOn = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsAbSwitchesOff))]
    private bool _isAbSwitchesOn;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFeedersOff))]
    private bool _isFeedersOn;

    public bool IsDtcsOff
    {
        get { return !IsDtcsOn; }
    }

    public bool IsAbSwitchesOff
    {
        get { return !IsAbSwitchesOn; }
    }

    public bool IsFeedersOff
    {
        get { return !IsFeedersOn; }
    }

    [ObservableProperty]
    private bool _hasNoItems;

    [ObservableProperty]
    private bool _hasItems;

    [ObservableProperty]
    private bool _showLoading;

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    private string _summaryText = string.Empty;

    // While a cancel runs: "Cancelling 12 of 40..."
    [ObservableProperty]
    private string _progressText = string.Empty;

    public ShutDownsViewModel(
        INavigationService navigation,
        ISessionService session,
        IOutageService outages,
        IGroupAdminService groups,
        ICommunityService communities,
        IDialogService dialogs,
        IToastService toasts)
    {
        _navigation = navigation;
        _session = session;
        _outages = outages;
        _groups = groups;
        _communities = communities;
        _dialogs = dialogs;
        _toasts = toasts;
    }

    // Called by the page every time it appears.
    public async Task LoadAsync()
    {
        if (!_session.IsAdmin)
        {
            await _navigation.GoToAsync(Routes.Splash);
            return;
        }

        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;
        ShowLoading = !_hasLoaded;

        try
        {
            OperationResult<List<Outage>> planned = await _outages.GetScheduledAsync();
            if (!planned.IsSuccess)
            {
                ErrorMessage = planned.ErrorMessage;
                return;
            }

            // The DTC, AB Switch and Feeder names come from the directory cache (no extra reads per DTC).
            Dictionary<string, string> names = new Dictionary<string, string>();
            OperationResult<List<AnnouncementGroup>> groups = await _groups.GetAllGroupsAsync();
            if (groups.IsSuccess && groups.Value != null)
            {
                for (int i = 0; i < groups.Value.Count; i++)
                {
                    names[groups.Value[i].Id] = groups.Value[i].Name;
                }
            }

            OperationResult<CommunityDirectory> directory = await _communities.GetDirectoryAsync();

            _planned = planned.Value ?? new List<Outage>();
            _names = names;
            _directory = directory.IsSuccess ? directory.Value : null;
            _feederMap = _directory != null
                ? FeederLabel.BuildMap(_directory.Communities, _directory.SuperCommunities)
                : new Dictionary<string, string>();

            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                _hasLoaded = true;
                RebuildItems();
            });
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("SHUT DOWNS LOAD ERROR: " + ex);
            ErrorMessage = "We could not load the Shut Downs. Please try again.";
        }
        finally
        {
            IsBusy = false;
            ShowLoading = false;
        }
    }

    [RelayCommand]
    private async Task RefreshAsync()
    {
        IsRefreshing = true;
        try
        {
            await LoadAsync();
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private void ShowDtcs()
    {
        SetMode(0);
    }

    [RelayCommand]
    private void ShowAbSwitches()
    {
        SetMode(1);
    }

    [RelayCommand]
    private void ShowFeeders()
    {
        SetMode(2);
    }

    private void SetMode(int mode)
    {
        _mode = mode;
        IsDtcsOn = mode == 0;
        IsAbSwitchesOn = mode == 1;
        IsFeedersOn = mode == 2;
        RebuildItems();
    }

    // The rows of the chosen tab: only what has a planned Shut Down.
    private void RebuildItems()
    {
        Items.Clear();

        Dictionary<string, Outage> byGroup = new Dictionary<string, Outage>();
        for (int i = 0; i < _planned.Count; i++)
        {
            byGroup[_planned[i].GroupId] = _planned[i];
        }

        if (_mode == 0)
        {
            for (int i = 0; i < _planned.Count; i++)
            {
                string name;
                if (!_names.TryGetValue(_planned[i].GroupId, out name!))
                {
                    name = "DTC";
                }

                Items.Add(ShutDownItem.ForDtc(_planned[i], name, FeederLabel.Get(_feederMap, _planned[i].GroupId), CancelRowAsync));
            }
        }
        else if (_directory != null)
        {
            if (_mode == 1)
            {
                for (int i = 0; i < _directory.Communities.Count; i++)
                {
                    Community community = _directory.Communities[i];
                    SuperCommunity? feeder = _directory.SuperOf(community);
                    AddGroupRow(community.Name, community.GroupIds, byGroup, feeder != null ? "Feeder: " + feeder.Name : string.Empty);
                }
            }
            else
            {
                for (int i = 0; i < _directory.SuperCommunities.Count; i++)
                {
                    SuperCommunity feeder = _directory.SuperCommunities[i];
                    AddGroupRow(feeder.Name, _directory.GroupIdsOfSuper(feeder.Id), byGroup, string.Empty);
                }
            }
        }

        HasItems = Items.Count > 0;
        HasNoItems = Items.Count == 0;

        string noun = _mode == 0 ? "DTC" : (_mode == 1 ? "AB Switch" : "Feeder");
        string plural = _mode == 0 ? "DTCs" : (_mode == 1 ? "AB Switches" : "Feeders");
        SummaryText = Items.Count == 1 ? "1 " + noun + " has a planned Shut Down" : Items.Count + " " + plural + " have a planned Shut Down";
    }

    // A row for an AB Switch or a Feeder, only when at least one of its DTCs has a planned Shut Down.
    private void AddGroupRow(string title, IEnumerable<string> memberIds, Dictionary<string, Outage> byGroup, string extra)
    {
        List<string> ids = new List<string>();
        int total = 0;
        Outage? first = null;
        bool sameTime = true;
        HashSet<string> seen = new HashSet<string>();

        foreach (string id in memberIds)
        {
            if (!seen.Add(id))
            {
                continue;
            }

            total++;
            Outage? outage;
            if (!byGroup.TryGetValue(id, out outage))
            {
                continue;
            }

            ids.Add(id);
            if (first == null)
            {
                first = outage;
            }
            else if (first.StartMs != outage.StartMs || first.EndMs != outage.EndMs)
            {
                sameTime = false;
            }
        }

        if (first == null)
        {
            return;
        }

        Items.Add(ShutDownItem.ForGroup(title, ids.Count, total, sameTime ? ShutDownItem.RangeText(first) : "Different times", extra, ids, CancelRowAsync));
    }

    private async Task CancelRowAsync(ShutDownItem item)
    {
        if (IsBusy)
        {
            return;
        }

        string question = item.GroupIds.Count == 1
            ? "Cancel the planned Shut Down of " + item.Title + "? Its members will see the cancelled message."
            : "Cancel the planned Shut Down of all " + item.GroupIds.Count + " DTCs in " + item.Title + "? Their members will see the cancelled message.";

        bool confirmed = await _dialogs.ConfirmAsync("Cancel Shut Down", question, "Cancel Shut Down", "Keep");
        if (!confirmed)
        {
            return;
        }

        await CancelIdsAsync(new List<string>(item.GroupIds));
    }

    // One tap cancels every planned Shut Down in the list below the tabs (all DTCs, whatever the tab).
    [RelayCommand]
    private async Task CancelAllAsync()
    {
        if (IsBusy || _planned.Count == 0)
        {
            return;
        }

        List<string> ids = new List<string>();
        for (int i = 0; i < _planned.Count; i++)
        {
            ids.Add(_planned[i].GroupId);
        }

        bool confirmed = await _dialogs.ConfirmAsync(
            "Cancel all Shut Downs",
            "Cancel the planned Shut Down of all " + ids.Count + " DTCs? Their members will see the cancelled message.",
            "Cancel all",
            "Keep");
        if (!confirmed)
        {
            return;
        }

        await CancelIdsAsync(ids);
    }

    // Cancels the planned Shut Down of these DTCs, a few at a time. The ones that fail stay planned.
    private async Task CancelIdsAsync(List<string> groupIds)
    {
        IsBusy = true;
        ErrorMessage = null;

        List<string> cancelled = new List<string>();
        List<string> failed = new List<string>();
        int finished = 0;

        try
        {
            using (SemaphoreSlim gate = new SemaphoreSlim(4))
            {
                List<Task> tasks = new List<Task>();
                for (int i = 0; i < groupIds.Count; i++)
                {
                    string groupId = groupIds[i];
                    tasks.Add(Task.Run(async () =>
                    {
                        await gate.WaitAsync();
                        try
                        {
                            OperationResult result = await _outages.CancelAsync(groupId);
                            lock (cancelled)
                            {
                                if (result.IsSuccess)
                                {
                                    cancelled.Add(groupId);
                                }
                                else
                                {
                                    string name;
                                    failed.Add(_names.TryGetValue(groupId, out name!) ? name : "DTC");
                                }

                                finished++;
                                int now = finished;
                                MainThread.BeginInvokeOnMainThread(() => ProgressText = "Cancelling " + now + " of " + groupIds.Count + "...");
                            }
                        }
                        finally
                        {
                            gate.Release();
                        }
                    }));
                }

                ProgressText = "Cancelling 0 of " + groupIds.Count + "...";
                await Task.WhenAll(tasks);
            }

            _planned.RemoveAll(o => cancelled.Contains(o.GroupId));
            RebuildItems();

            if (failed.Count == 0)
            {
                _toasts.Show(cancelled.Count == 1 ? "Shut Down cancelled" : cancelled.Count + " Shut Downs cancelled");
            }
            else
            {
                ErrorMessage = "Cancelled " + cancelled.Count + ". Could not cancel: " + string.Join(", ", failed) + ". Try again.";
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("CANCEL SHUT DOWNS ERROR: " + ex);
            ErrorMessage = "Something went wrong. Pull down to refresh and check which Shut Downs are still planned.";
        }
        finally
        {
            ProgressText = string.Empty;
            IsBusy = false;
        }
    }
}
