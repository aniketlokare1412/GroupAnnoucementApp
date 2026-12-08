using System.Collections.ObjectModel;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using GroupAnnouncementApp.Helpers;
using GroupAnnouncementApp.Models;
using GroupAnnouncementApp.Services.Interfaces;

namespace GroupAnnouncementApp.ViewModels;

// "Send to" on the Plan a Shut Down page: two tabs, DTCs and Feeders, with tick lists right on the page (no second screen).
//  - DTCs: search, tick any DTCs.
//  - Feeders: tick a Feeder and every active DTC under it is included.
// The Shut Down goes to every ticked DTC plus every DTC of the ticked Feeders (each DTC once).
public partial class InlineAudienceSelector : ObservableObject
{
    private readonly IGroupAdminService _groups;
    private readonly ICommunityService _communities;

    private readonly List<AbSwitchPickItem> _allDtcRows = new List<AbSwitchPickItem>();
    private readonly Dictionary<string, string> _dtcNames = new Dictionary<string, string>();
    private readonly Dictionary<string, List<string>> _feederDtcIds = new Dictionary<string, List<string>>();
    private bool _isLoaded;

    // The DTC list shows only the DTCs that match the search.
    public ObservableCollection<AbSwitchPickItem> DtcRows { get; } = new ObservableCollection<AbSwitchPickItem>();

    public ObservableCollection<AbSwitchPickItem> FeederRows { get; } = new ObservableCollection<AbSwitchPickItem>();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDtcsOff))]
    private bool _isDtcsOn = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsFeedersOff))]
    private bool _isFeedersOn;

    public bool IsDtcsOff
    {
        get { return !IsDtcsOn; }
    }

    public bool IsFeedersOff
    {
        get { return !IsFeedersOn; }
    }

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _summaryText = "No DTCs selected";

    [ObservableProperty]
    private bool _hasNoDtcRows;

    [ObservableProperty]
    private bool _hasNoFeeders;

    public InlineAudienceSelector(IGroupAdminService groups, ICommunityService communities)
    {
        _groups = groups;
        _communities = communities;
    }

    // Loads the active DTCs and the Feeders once. Returns a message when something could not be loaded.
    public async Task<string?> LoadAsync()
    {
        if (_isLoaded)
        {
            return null;
        }

        OperationResult<List<AnnouncementGroup>> groups = await _groups.GetAllGroupsAsync();
        if (!groups.IsSuccess || groups.Value == null)
        {
            return groups.ErrorMessage ?? "We could not load the DTCs.";
        }

        OperationResult<CommunityDirectory> directoryResult = await _communities.GetDirectoryAsync();
        CommunityDirectory? directory = directoryResult.IsSuccess ? directoryResult.Value : null;
        Dictionary<string, string> feederMap = directory != null
            ? FeederLabel.BuildMap(directory.Communities, directory.SuperCommunities)
            : new Dictionary<string, string>();

        // Only ACTIVE DTCs can get a Shut Down.
        List<AnnouncementGroup> active = new List<AnnouncementGroup>();
        for (int i = 0; i < groups.Value.Count; i++)
        {
            if (groups.Value[i].IsActive)
            {
                active.Add(groups.Value[i]);
            }
        }

        active.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));

        HashSet<string> activeIds = new HashSet<string>();
        for (int i = 0; i < active.Count; i++)
        {
            AnnouncementGroup group = active[i];
            activeIds.Add(group.Id);
            _dtcNames[group.Id] = group.Name;

            string detail = CommunityText.NumberText(group.Number);
            string feeder = FeederLabel.Get(feederMap, group.Id);
            if (feeder.Length > 0)
            {
                detail = detail + " - " + feeder;
            }

            AbSwitchPickItem row = AbSwitchPickItem.Create(group.Id, group.Name, detail);
            row.PropertyChanged += OnRowChanged;
            _allDtcRows.Add(row);
        }

        if (directory != null)
        {
            List<SuperCommunity> supers = new List<SuperCommunity>(directory.SuperCommunities);
            supers.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));

            for (int i = 0; i < supers.Count; i++)
            {
                List<string> ids = new List<string>();
                foreach (string id in directory.GroupIdsOfSuper(supers[i].Id))
                {
                    if (activeIds.Contains(id) && !ids.Contains(id))
                    {
                        ids.Add(id);
                    }
                }

                // A Feeder with no active DTC has nobody to send to.
                if (ids.Count == 0)
                {
                    continue;
                }

                _feederDtcIds[supers[i].Id] = ids;
                AbSwitchPickItem row = AbSwitchPickItem.Create(supers[i].Id, supers[i].Name, CommunityText.Count(ids.Count, "DTC", "DTCs"));
                row.PropertyChanged += OnRowChanged;
                FeederRows.Add(row);
            }
        }

        HasNoFeeders = FeederRows.Count == 0;
        _isLoaded = true;
        FilterDtcs();
        UpdateSummary();

        return directory == null ? "Feeders could not be loaded. You can still choose DTCs." : null;
    }

    partial void OnSearchTextChanged(string value)
    {
        FilterDtcs();
    }

    private void FilterDtcs()
    {
        string term = (SearchText ?? string.Empty).Trim();
        DtcRows.Clear();
        for (int i = 0; i < _allDtcRows.Count; i++)
        {
            AbSwitchPickItem row = _allDtcRows[i];
            if (term.Length == 0
                || row.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                || row.DetailText.Contains(term, StringComparison.OrdinalIgnoreCase))
            {
                DtcRows.Add(row);
            }
        }

        HasNoDtcRows = DtcRows.Count == 0;
    }

    private void OnRowChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AbSwitchPickItem.IsOn))
        {
            UpdateSummary();
        }
    }

    [RelayCommand]
    private void ShowDtcs()
    {
        IsDtcsOn = true;
        IsFeedersOn = false;
    }

    [RelayCommand]
    private void ShowFeeders()
    {
        IsDtcsOn = false;
        IsFeedersOn = true;
    }

    // Ticks every DTC that matches the search.
    [RelayCommand]
    private void SelectShown()
    {
        for (int i = 0; i < DtcRows.Count; i++)
        {
            DtcRows[i].IsOn = true;
        }
    }

    [RelayCommand]
    private void ClearAll()
    {
        for (int i = 0; i < _allDtcRows.Count; i++)
        {
            _allDtcRows[i].IsOn = false;
        }

        for (int i = 0; i < FeederRows.Count; i++)
        {
            FeederRows[i].IsOn = false;
        }
    }

    // Every ticked DTC plus every DTC of the ticked Feeders, each once.
    public List<string> SelectedGroupIds()
    {
        List<string> ids = new List<string>();
        HashSet<string> seen = new HashSet<string>();

        for (int i = 0; i < _allDtcRows.Count; i++)
        {
            if (_allDtcRows[i].IsOn && seen.Add(_allDtcRows[i].Id))
            {
                ids.Add(_allDtcRows[i].Id);
            }
        }

        for (int i = 0; i < FeederRows.Count; i++)
        {
            List<string>? feederIds;
            if (FeederRows[i].IsOn && _feederDtcIds.TryGetValue(FeederRows[i].Id, out feederIds))
            {
                for (int j = 0; j < feederIds.Count; j++)
                {
                    if (seen.Add(feederIds[j]))
                    {
                        ids.Add(feederIds[j]);
                    }
                }
            }
        }

        return ids;
    }

    private void UpdateSummary()
    {
        int count = SelectedGroupIds().Count;
        SummaryText = count == 0 ? "No DTCs selected" : (count == 1 ? "1 DTC selected" : count + " DTCs selected");
    }

    public string NameOf(string groupId)
    {
        string? name;
        return _dtcNames.TryGetValue(groupId, out name) ? name : "DTC";
    }

    // After a partly failed send: the DTCs that already have the Shut Down are dropped, the rest stay ticked as single DTCs.
    public void RemoveDone(IEnumerable<string> doneIds)
    {
        HashSet<string> remaining = new HashSet<string>(SelectedGroupIds());
        foreach (string id in doneIds)
        {
            remaining.Remove(id);
        }

        for (int i = 0; i < FeederRows.Count; i++)
        {
            FeederRows[i].IsOn = false;
        }

        for (int i = 0; i < _allDtcRows.Count; i++)
        {
            _allDtcRows[i].IsOn = remaining.Contains(_allDtcRows[i].Id);
        }
    }
}
