using GroupAnnouncementApp.Models;

namespace GroupAnnouncementApp.Helpers;

// "Feeder: Konkan" for a DTC, from the AB Switches it is in. Built once per list, not once per row.
public static class FeederLabel
{
    // DTC id -> "Feeder: A" or "Feeders: A, B". DTCs that are in no Feeder are not in the map.
    public static Dictionary<string, string> BuildMap(IEnumerable<Community> communities, IEnumerable<SuperCommunity> supers)
    {
        Dictionary<string, string> superNames = new Dictionary<string, string>();
        foreach (SuperCommunity super in supers)
        {
            superNames[super.Id] = super.Name;
        }

        Dictionary<string, List<string>> namesByGroup = new Dictionary<string, List<string>>();
        foreach (Community community in communities)
        {
            string? feederName;
            if (string.IsNullOrEmpty(community.SuperCommunityId) || !superNames.TryGetValue(community.SuperCommunityId, out feederName))
            {
                continue;
            }

            for (int i = 0; i < community.GroupIds.Count; i++)
            {
                List<string>? names;
                if (!namesByGroup.TryGetValue(community.GroupIds[i], out names))
                {
                    names = new List<string>();
                    namesByGroup[community.GroupIds[i]] = names;
                }

                if (!names.Contains(feederName))
                {
                    names.Add(feederName);
                }
            }
        }

        Dictionary<string, string> map = new Dictionary<string, string>();
        foreach (KeyValuePair<string, List<string>> pair in namesByGroup)
        {
            pair.Value.Sort(StringComparer.OrdinalIgnoreCase);
            map[pair.Key] = (pair.Value.Count == 1 ? "Feeder: " : "Feeders: ") + string.Join(", ", pair.Value);
        }

        return map;
    }

    public static string Get(Dictionary<string, string>? map, string groupId)
    {
        string? text;
        return map != null && map.TryGetValue(groupId, out text) ? text : string.Empty;
    }
}
