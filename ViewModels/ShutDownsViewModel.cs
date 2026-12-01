using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GroupAnnouncementApp.Helpers;
using GroupAnnouncementApp.Models;
using GroupAnnouncementApp.Services.Interfaces;

namespace GroupAnnouncementApp.ViewModels;

// Admin: every planned Shut Down of every DTC in one list. Cancel one, or all of them with one tap.
public partial class ShutDownsViewModel : BaseViewModel
{
    private readonly INavigationService _navigation;
    private readonly ISessionService _session;
    private readonly IOutageService _outages;
    private readonly IGroupAdminService _groups;
    private readonly IDialogService _dialogs;
    private readonly IToastService _toasts;

    private bool _hasLoaded;

    public ObservableCollection<ShutDownItem> Items { get; } = new ObservableCollection<ShutDownItem>();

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

    // While "Cancel all" runs: "Cancelling 12 of 40..."
    [ObservableProperty]
    private string _progressText = string.Empty;

    public ShutDownsViewModel(
        INavigationService navigation,
        ISessionService session,
        IOutageService outages,
        IGroupAdminService groups,
        IDialogService dialogs,
        IToastService toasts)
    {
        _navigation = navigation;
        _session = session;
        _outages = outages;
        _groups = groups;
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

            // The DTC names (read from the directory cache, no extra reads per DTC).
            Dictionary<string, string> names = new Dictionary<string, string>();
            OperationResult<List<AnnouncementGroup>> groups = await _groups.GetAllGroupsAsync();
            if (groups.IsSuccess && groups.Value != null)
            {
                for (int i = 0; i < groups.Value.Count; i++)
                {
                    names[groups.Value[i].Id] = groups.Value[i].Name;
                }
            }

            List<ShutDownItem> rows = new List<ShutDownItem>();
            List<Outage> list = planned.Value ?? new List<Outage>();
            for (int i = 0; i < list.Count; i++)
            {
                string name;
                if (!names.TryGetValue(list[i].GroupId, out name!))
                {
                    name = "DTC";
                }

                rows.Add(ShutDownItem.From(list[i], name, CancelOneAsync));
            }

            await MainThread.InvokeOnMainThreadAsync(() =>
            {
                Items.Clear();
                for (int i = 0; i < rows.Count; i++)
                {
                    Items.Add(rows[i]);
                }

                _hasLoaded = true;
                UpdateSummary();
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

    private void UpdateSummary()
    {
        HasItems = Items.Count > 0;
        HasNoItems = Items.Count == 0;
        SummaryText = Items.Count == 1 ? "1 DTC has a planned Shut Down" : Items.Count + " DTCs have a planned Shut Down";
    }

    private async Task CancelOneAsync(ShutDownItem item)
    {
        if (IsBusy)
        {
            return;
        }

        bool confirmed = await _dialogs.ConfirmAsync(
            "Cancel Shut Down",
            "Cancel the planned Shut Down of " + item.DtcName + "? Its members will see the cancelled message.",
            "Cancel Shut Down",
            "Keep");
        if (!confirmed)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;
        try
        {
            OperationResult result = await _outages.CancelAsync(item.GroupId);
            if (!result.IsSuccess)
            {
                ErrorMessage = result.ErrorMessage;
                return;
            }

            Items.Remove(item);
            UpdateSummary();
            _toasts.Show("Shut Down cancelled");
        }
        finally
        {
            IsBusy = false;
        }
    }

    // One tap cancels every planned Shut Down (a few at a time). The ones that fail stay in the list.
    [RelayCommand]
    private async Task CancelAllAsync()
    {
        if (IsBusy || Items.Count == 0)
        {
            return;
        }

        List<ShutDownItem> todo = new List<ShutDownItem>(Items);
        bool confirmed = await _dialogs.ConfirmAsync(
            "Cancel all Shut Downs",
            "Cancel the planned Shut Down of all " + todo.Count + " DTCs? Their members will see the cancelled message.",
            "Cancel all",
            "Keep");
        if (!confirmed)
        {
            return;
        }

        IsBusy = true;
        ErrorMessage = null;

        List<ShutDownItem> cancelled = new List<ShutDownItem>();
        List<string> failed = new List<string>();
        int finished = 0;

        try
        {
            using (SemaphoreSlim gate = new SemaphoreSlim(4))
            {
                List<Task> tasks = new List<Task>();
                for (int i = 0; i < todo.Count; i++)
                {
                    ShutDownItem item = todo[i];
                    tasks.Add(Task.Run(async () =>
                    {
                        await gate.WaitAsync();
                        try
                        {
                            OperationResult result = await _outages.CancelAsync(item.GroupId);
                            lock (cancelled)
                            {
                                if (result.IsSuccess)
                                {
                                    cancelled.Add(item);
                                }
                                else
                                {
                                    failed.Add(item.DtcName);
                                }

                                finished++;
                                int now = finished;
                                MainThread.BeginInvokeOnMainThread(() => ProgressText = "Cancelling " + now + " of " + todo.Count + "...");
                            }
                        }
                        finally
                        {
                            gate.Release();
                        }
                    }));
                }

                ProgressText = "Cancelling 0 of " + todo.Count + "...";
                await Task.WhenAll(tasks);
            }

            for (int i = 0; i < cancelled.Count; i++)
            {
                Items.Remove(cancelled[i]);
            }

            UpdateSummary();

            if (failed.Count == 0)
            {
                _toasts.Show(cancelled.Count + " Shut Downs cancelled");
            }
            else
            {
                ErrorMessage = "Cancelled " + cancelled.Count + ". Could not cancel: " + string.Join(", ", failed) + ". Try again.";
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("CANCEL ALL SHUT DOWNS ERROR: " + ex);
            ErrorMessage = "Something went wrong. Pull down to refresh and check which Shut Downs are still planned.";
        }
        finally
        {
            ProgressText = string.Empty;
            IsBusy = false;
        }
    }
}
