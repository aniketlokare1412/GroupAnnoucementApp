using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GroupAnnouncementApp.Helpers;
using GroupAnnouncementApp.Models;
using GroupAnnouncementApp.Services.Interfaces;

namespace GroupAnnouncementApp.ViewModels;

// Admin: plan a Shut Down for one or more DTCs or Feeders. The date, the from and to time, when members should start
// seeing the message (now, or later) and who gets it: the DTCs / Feeders are ticked right on this page.
public partial class OutageEditViewModel : BaseViewModel
{
    private readonly INavigationService _navigation;
    private readonly ISessionService _session;
    private readonly IOutageService _outageService;
    private readonly IToastService _toasts;

    private bool _isLoaded;

    // The DTCs / Feeders ticked on this page.
    public InlineAudienceSelector Audience { get; }

    [ObservableProperty]
    private DateTime _outageDate = DateTime.Today.AddDays(1);

    [ObservableProperty]
    private TimeSpan _fromTime = new TimeSpan(10, 0, 0);

    [ObservableProperty]
    private TimeSpan _toTime = new TimeSpan(17, 0, 0);

    // On: members see the message right away. Off: pick the date and time it appears.
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowPublishLater))]
    private bool _publishNow = true;

    [ObservableProperty]
    private DateTime _publishDate = DateTime.Today;

    [ObservableProperty]
    private TimeSpan _publishTime = new TimeSpan(9, 0, 0);

    public bool ShowPublishLater => !PublishNow;

    public OutageEditViewModel(
        INavigationService navigation,
        ISessionService session,
        IOutageService outageService,
        IGroupAdminService groupService,
        ICommunityService communityService,
        IToastService toasts)
    {
        _navigation = navigation;
        _session = session;
        _outageService = outageService;
        _toasts = toasts;
        Audience = new InlineAudienceSelector(groupService, communityService);
    }

    // Called by the page every time it appears.
    public async Task LoadAsync()
    {
        if (!_session.IsAdmin)
        {
            await _navigation.GoToAsync(Routes.Splash);
            return;
        }

        if (_isLoaded)
        {
            return;
        }

        _isLoaded = true;

        try
        {
            string? note = await Audience.LoadAsync();
            if (note != null)
            {
                ErrorMessage = note;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("SHUT DOWN FORM LOAD ERROR: " + ex);
            ErrorMessage = "We could not load the DTCs. Please go back and try again.";
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (IsBusy)
        {
            return;
        }

        ErrorMessage = null;

        List<string> chosen = Audience.SelectedGroupIds();
        if (chosen.Count == 0)
        {
            ErrorMessage = "Choose the DTCs or Feeders for this Shut Down.";
            return;
        }

        DateTimeOffset now = DateTimeOffset.Now;
        DateTimeOffset start = new DateTimeOffset(OutageDate.Date + FromTime);
        DateTimeOffset end = new DateTimeOffset(OutageDate.Date + ToTime);
        DateTimeOffset publishAt = PublishNow ? now : new DateTimeOffset(PublishDate.Date + PublishTime);

        if (end <= start)
        {
            ErrorMessage = "The Shut Down must end after it starts.";
            return;
        }

        if (start <= now)
        {
            ErrorMessage = "Choose a date and time in the future.";
            return;
        }

        if (publishAt > start)
        {
            ErrorMessage = "Members must see the message before the Shut Down starts.";
            return;
        }

        IsBusy = true;
        bool leavePage = false;
        try
        {
            List<string> failed = new List<string>();
            List<string> done = new List<string>();
            for (int i = 0; i < chosen.Count; i++)
            {
                OperationResult result = await _outageService.ScheduleAsync(chosen[i], start, end, publishAt);
                if (result.IsSuccess)
                {
                    done.Add(chosen[i]);
                }
                else
                {
                    failed.Add(Audience.NameOf(chosen[i]) + ": " + result.ErrorMessage);
                }
            }

            if (failed.Count > 0)
            {
                // The DTCs that already have the Shut Down are dropped, so Schedule again only retries the rest.
                Audience.RemoveDone(done);
                ErrorMessage = string.Join("\n", failed);
                return;
            }

            leavePage = true;
        }
        finally
        {
            IsBusy = false;
        }

        if (leavePage)
        {
            // Go back first, then show the toast (the toast waits for the next page).
            await _navigation.GoToAsync("..");
            _toasts.Show(chosen.Count == 1 ? "Shut Down scheduled" : "Shut Down scheduled for " + chosen.Count + " DTCs");
        }
    }
}
