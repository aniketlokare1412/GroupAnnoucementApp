using GroupAnnouncementApp.Models;

namespace GroupAnnouncementApp.Repositories.Interfaces;

public interface IOutageRepository
{
    // All methods throw on failure. The service layer catches and converts to OperationResult.
    Task SetAsync(string groupId, Outage outage);

    // Returns null when the group has no outage.
    Task<Outage?> GetAsync(string groupId);

    // Admin: every outage that is still "Scheduled", from all groups, in ONE query (needs the collection group index on
    // outages.status, see firestore.indexes.json, and the collection group rule in firestore.rules).
    Task<List<Outage>> GetScheduledAsync();

    Task CancelAsync(string groupId, long cancelledAtMs);

    // Removes the outage document for good (used to clear a cancelled outage message).
    Task DeleteAsync(string groupId);
}
