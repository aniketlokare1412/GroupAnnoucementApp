namespace GroupAnnouncementApp.Helpers;

public static class Routes
{
    // ---- Full-screen pages (no tab bar) ----
    public const string Splash = "//splash";

    // The Welcome page (sign in + create account in one page). The route name is kept as "login".
    public const string Login = "//login";

    public const string CompleteProfile = "//completeprofile";

    // New admins choose their password here before they see the admin tabs.
    public const string SetPassword = "//setpassword";

    // ---- Admin tab bar: Home, Groups, Users ----
    public const string AdminHome = "//adminshell/adminhome";
    public const string AdminGroups = "//adminshell/admingroups";
    public const string AdminUsers = "//adminshell/adminusers";

    // ---- Member tab bar: Home, Discover ----
    public const string MemberHome = "//membershell/memberhome";
    public const string MemberDiscover = "//membershell/memberdiscover";

    // ---- Pages pushed on top of a tab ----
    // Account (profile + two-step log out). Opened from the avatar at the top of Home.
    public const string Account = "account";

    // Used for both "new group" and "edit group" (groupedit?groupId=...).
    public const string GroupEdit = "groupedit";

    // Used for all four community screens: new / edit community and new / edit super community
    // (communityedit?kind=community|super&communityId=...). No communityId = create.
    public const string CommunityEdit = "communityedit";

    // Admin: full-screen picker for who an announcement or outage goes to (groups, communities, super communities).
    public const string AudiencePicker = "audiencepicker";

    // Admin: read-only tree of super communities, communities and groups. Opened from the Groups tab header.
    public const string Structure = "structure";

    // Admin: people who asked to become administrators. Opened from Home.
    public const string AdminRequests = "adminrequests";

    // Admin: every planned Shut Down in one list, cancel one or all. Opened from Home.
    public const string ShutDowns = "shutdowns";

    // A member fills in their details and sends the request to become an admin. Opened from Account.
    public const string AdminRequestForm = "adminrequestform";

    // Admin: schedule a planned outage. Opened from Home.
    public const string OutageEdit = "outageedit";

    // Admin: members of one group (groupmembers?groupId=...) and the add-members picker.
    public const string GroupMembers = "groupmembers";

    public const string AddMembers = "addmembers";

    // Admin: pick a group, then see/manage its announcements. (No longer reachable from the UI;
    // the admin Groups tab opens a group's announcements directly. Removed in a later phase.)
    public const string AnnouncementGroups = "announcementgroups";

    // One group's announcements (announcements?groupId=...&groupName=...). Admins and members.
    public const string Announcements = "announcements";

    // Admin: new / edit announcement. No groupId = pick one or more groups.
    // announcementedit?groupId=..&groupName=..  = new for that group
    // announcementedit?groupId=..&groupName=..&announcementId=..  = edit
    public const string AnnouncementEdit = "announcementedit";
}
