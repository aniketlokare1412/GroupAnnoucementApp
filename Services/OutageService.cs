using GroupAnnouncementApp.Helpers;
using GroupAnnouncementApp.Models;
using GroupAnnouncementApp.Repositories.Interfaces;
using GroupAnnouncementApp.Services.Interfaces;

namespace GroupAnnouncementApp.Services;

public class OutageService : IOutageService
{
    private readonly ISessionService _session;
    private readonly IAuthService _authService;
    private readonly IOutageRepository _outageRepository;
    private readonly IFeedService _feed;

    public OutageService(ISessionService session, IAuthService authService, IOutageRepository outageRepository, IFeedService feed)
    {
        _feed = feed;
        _session = session;
        _authService = authService;
        _outageRepository = outageRepository;
    }

    public async Task<OperationResult> ScheduleAsync(string groupId, DateTimeOffset start, DateTimeOffset end, DateTimeOffset publishAt)
    {
        string? uid = _authService.GetCurrentUserId();
        if (uid == null || !_session.IsAdmin)
        {
            return OperationResult.Fail("Only administrators can schedule a Shut Down.");
        }

        if (end <= start)
        {
            return OperationResult.Fail("The Shut Down must end after it starts.");
        }

        if (publishAt > start)
        {
            return OperationResult.Fail("The message must be published before the Shut Down starts.");
        }

        long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        try
        {
            // One outage per group at a time: the old one must be cancelled (or over) first.
            Outage? existing = await ServiceHelper.WithTimeoutAsync(_outageRepository.GetAsync(groupId));
            if (existing != null && existing.Status == OutageText.Scheduled && existing.EndMs > nowMs)
            {
                return OperationResult.Fail("This DTC already has a planned Shut Down. Cancel it first.");
            }

            Outage outage = new Outage();
            outage.GroupId = groupId;
            outage.Status = OutageText.Scheduled;
            outage.StartMs = start.ToUnixTimeMilliseconds();
            outage.EndMs = end.ToUnixTimeMilliseconds();
            outage.PublishAtMs = publishAt.ToUnixTimeMilliseconds();
            outage.CancelledAtMs = 0;
            outage.CreatedBy = uid;

            await ServiceHelper.WithTimeoutAsync(_outageRepository.SetAsync(groupId, outage));
            await _feed.OutageScheduledAsync(groupId, outage);
            return OperationResult.Success();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("SCHEDULE OUTAGE ERROR: " + ex);
            return OperationResult.Fail(ServiceHelper.MapError(ex, "We could not schedule the Shut Down. Please try again."));
        }
    }

    public async Task<OperationResult<List<Outage>>> GetScheduledAsync()
    {
        if (!_session.IsAdmin)
        {
            return OperationResult<List<Outage>>.Fail("Only administrators can see the planned Shut Downs.");
        }

        try
        {
            List<Outage> all = await ServiceHelper.WithTimeoutAsync(_outageRepository.GetScheduledAsync());
            long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

            // Only the ones that are not over yet, soonest first.
            List<Outage> planned = new List<Outage>();
            for (int i = 0; i < all.Count; i++)
            {
                if (all[i].EndMs > nowMs)
                {
                    planned.Add(all[i]);
                }
            }

            planned.Sort((a, b) => a.StartMs.CompareTo(b.StartMs));
            return OperationResult<List<Outage>>.Success(planned);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("LOAD PLANNED OUTAGES ERROR: " + ex);
            return OperationResult<List<Outage>>.Fail(ServiceHelper.MapError(ex, "We could not load the planned Shut Downs."));
        }
    }

    public async Task<OperationResult> CancelAsync(string groupId)
    {
        if (!_session.IsAdmin)
        {
            return OperationResult.Fail("Only administrators can cancel a Shut Down.");
        }

        try
        {
            Outage? existing = await ServiceHelper.WithTimeoutAsync(_outageRepository.GetAsync(groupId));
            long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            if (existing == null || existing.Status != OutageText.Scheduled || existing.EndMs <= nowMs)
            {
                return OperationResult.Fail("There is no planned Shut Down to cancel.");
            }

            await ServiceHelper.WithTimeoutAsync(_outageRepository.CancelAsync(groupId, nowMs));
            await _feed.OutageCancelledAsync(groupId, nowMs);
            return OperationResult.Success();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("CANCEL OUTAGE ERROR: " + ex);
            return OperationResult.Fail(ServiceHelper.MapError(ex, "We could not cancel the Shut Down. Please try again."));
        }
    }

    public async Task<OperationResult> DeleteAsync(string groupId)
    {
        if (!_session.IsAdmin)
        {
            return OperationResult.Fail("Only administrators can delete a Shut Down message.");
        }

        if (string.IsNullOrEmpty(groupId))
        {
            return OperationResult.Fail("Unknown DTC.");
        }

        try
        {
            Outage? existing = await ServiceHelper.WithTimeoutAsync(_outageRepository.GetAsync(groupId));
            if (existing == null)
            {
                return OperationResult.Fail("There is no Shut Down message to delete.");
            }

            if (existing.Status != OutageText.Cancelled)
            {
                return OperationResult.Fail("Cancel the Shut Down first, then delete the message.");
            }

            await ServiceHelper.WithTimeoutAsync(_outageRepository.DeleteAsync(groupId));
            await _feed.OutageRemovedAsync(groupId);
            return OperationResult.Success();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("DELETE OUTAGE ERROR: " + ex);
            return OperationResult.Fail(ServiceHelper.MapError(ex, "We could not delete the Shut Down message. Please try again."));
        }
    }

    public async Task<OperationResult<Outage?>> GetAsync(string groupId)
    {
        try
        {
            Outage? outage = await ServiceHelper.WithTimeoutAsync(_outageRepository.GetAsync(groupId));
            return OperationResult<Outage?>.Success(outage);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine("LOAD OUTAGE ERROR: " + ex);
            return OperationResult<Outage?>.Fail(ServiceHelper.MapError(ex, "We could not load the Shut Down."));
        }
    }
}
