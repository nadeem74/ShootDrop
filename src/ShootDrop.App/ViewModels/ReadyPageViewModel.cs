using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ShootDrop.App.Services;
using ShootDrop.Core;
using ShootDrop.Core.Media;
using ShootDrop.Core.Settings;

namespace ShootDrop.App.ViewModels;

/// <summary>One card line: name, device, what it will copy.</summary>
public sealed record CardRow(string Name, string Device, string Stat, bool Included, bool NeedsFolder)
{
    public bool Excluded => !Included;
}

/// <summary>The compact "Ready to copy" window (FR-22): one click, last setup (FR-20).</summary>
public sealed partial class ReadyPageViewModel : PageViewModel
{
    private const string LastUsed = "Last used";
    private readonly ShootDropContext _ctx;
    private CopyPreview? _preview;
    private int _version;

    [ObservableProperty] private string? _selectedSetup;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CopyNowCommand))]
    private string _projectName;

    [ObservableProperty] private string _buttonText = "Copy now";
    [ObservableProperty] private string _status = "Looking for cards…";
    [ObservableProperty] private bool _hasStatus = true;

    /// <summary>True when the status is a problem that stops the copy (shown in red).</summary>
    [ObservableProperty] private bool _statusIsProblem;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(CopyNowCommand))]
    private bool _canCopy;

    public ReadyPageViewModel(ShootDropContext ctx)
    {
        _ctx = ctx;
        SetupNames.Add(LastUsed);
        foreach (var s in ctx.Settings.Setups) SetupNames.Add(s.Name);
        _selectedSetup = LastUsed;
        RestoreDates();
        _projectName = ctx.NameFor(EffectiveSetup().Date);
    }

    public override bool Compact => true;

    public ObservableCollection<string> SetupNames { get; } = [];

    // ---- Which day(s): the setup's own dates, a quick choice, or picked on a calendar ---------------
    public string[] DateOptions { get; } = ["Setup's dates", "Today", "Yesterday", "Last 3 days", "Pick dates…"];
    private const int PickIndex = 4;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPicking))]
    private int _dateIndex;

    [ObservableProperty] private DateTime? _pickFrom;
    [ObservableProperty] private DateTime? _pickTo;

    public bool IsPicking => DateIndex == PickIndex;

    partial void OnDateIndexChanged(int value)
    {
        if (value == PickIndex && PickFrom is null) PickFrom = _ctx.Today.ToDateTime(TimeOnly.MinValue);
        ShareDates();
        _ = RefreshAsync();
    }

    partial void OnPickFromChanged(DateTime? value) { ShareDates(); _ = RefreshAsync(); }

    partial void OnPickToChanged(DateTime? value) { ShareDates(); _ = RefreshAsync(); }

    /// <summary>Hands the picked dates to More options (and back), so switching screens keeps them.</summary>
    private void ShareDates()
    {
        _ctx.DateDraft = DateIndex == 0 ? null : EffectiveSetup().Date;
    }

    /// <summary>Coming back to a kept screen: take over dates and name changed in More options meanwhile.</summary>
    private void CatchUp()
    {
        // Setups saved or deleted in More options meanwhile.
        var names = _ctx.Settings.Setups.Select(x => x.Name).ToList();
        if (!SetupNames.Skip(1).SequenceEqual(names))
        {
            var selected = SelectedSetup;
            SetupNames.Clear();
            SetupNames.Add(LastUsed);
            foreach (var n in names) SetupNames.Add(n);
            SelectedSetup = selected is not null && SetupNames.Contains(selected) ? selected : LastUsed;
        }

        var wanted = _ctx.DateDraft;
        var current = DateIndex == 0 ? null : EffectiveSetup().Date;
        if (wanted != current)
        {
            if (wanted is null) DateIndex = 0;
            else
            {
                switch (wanted.Kind)
                {
                    case DateRuleKind.Today: DateIndex = 1; break;
                    case DateRuleKind.Yesterday: DateIndex = 2; break;
                    case DateRuleKind.LastDays when wanted.Days == 3: DateIndex = 3; break;
                    default:
                        var (from, to) = wanted.Resolve(_ctx.Today);
                        PickFrom = from.ToDateTime(TimeOnly.MinValue);
                        PickTo = to == from ? null : to.ToDateTime(TimeOnly.MinValue);
                        DateIndex = PickIndex;
                        break;
                }
            }
        }
        ProjectName = _ctx.NameFor(EffectiveSetup().Date);
    }

    /// <summary>Shows the dates picked on the other screen, if any. Called from the constructor: sets fields only.</summary>
#pragma warning disable MVVMTK0034 // fields on purpose: no change handlers or refresh while constructing
    private void RestoreDates()
    {
        if (_ctx.DateDraft is not { } d) return;
        switch (d.Kind)
        {
            case DateRuleKind.Today: _dateIndex = 1; break;
            case DateRuleKind.Yesterday: _dateIndex = 2; break;
            case DateRuleKind.LastDays when d.Days == 3: _dateIndex = 3; break;
            default:
                var (from, to) = d.Resolve(_ctx.Today);
                _pickFrom = from.ToDateTime(TimeOnly.MinValue);
                _pickTo = to == from ? null : to.ToDateTime(TimeOnly.MinValue);
                _dateIndex = PickIndex;
                break;
        }
    }
#pragma warning restore MVVMTK0034

    /// <summary>The chosen setup with the date choice from this window applied.</summary>
    private Setup EffectiveSetup()
    {
        var setup = CurrentSetup();
        DateRule? date = DateIndex switch
        {
            1 => DateRule.Today,
            2 => DateRule.Yesterday,
            3 => DateRule.LastDays(3),
            PickIndex => Picked(),
            _ => null,
        };
        return date is null ? setup : setup with { Date = date };
    }

    private DateRule Picked()
    {
        var from = DateOnly.FromDateTime(PickFrom ?? _ctx.Today.ToDateTime(TimeOnly.MinValue));
        var to = PickTo is { } t ? DateOnly.FromDateTime(t) : from;
        return to < from ? DateRule.Between(to, from) : DateRule.Between(from, to);
    }
    public ObservableCollection<CardRow> Cards { get; } = [];
    public ObservableCollection<string> Pills { get; } = [];

    private bool _shownBefore;

    public override void OnShown()
    {
        if (_shownBefore) CatchUp();
        _shownBefore = true;
        LoadRecentProjects();
        _ctx.Phone?.Want(EffectiveSetup().Date); // a plugged-in iPhone brings in these days' videos
        _ctx.Monitor.Changed += OnCardsChanged;
        _ = RefreshAsync();
    }

    public override void OnHidden() => _ctx.Monitor.Changed -= OnCardsChanged;

    private void OnCardsChanged(object? sender, EventArgs e) => _ = RefreshAsync();

    partial void OnSelectedSetupChanged(string? value) => _ = RefreshAsync();

    private Setup CurrentSetup() =>
        SelectedSetup is null or LastUsed
            ? _ctx.Settings.CurrentSetup
            : _ctx.Settings.FindSetup(SelectedSetup) ?? _ctx.Settings.CurrentSetup;

    private async Task RefreshAsync()
    {
        var version = ++_version;
        var setup = EffectiveSetup();
        if (_ctx.ProjectNameDraft is null) ProjectName = _ctx.DefaultNameFor(setup.Date); // follows the dates until you type a name
        Pills.Clear();
        Pills.Add(setup.Date.Describe(_ctx.Today));
        Pills.Add(Format.Kinds(setup.Kinds));
        Pills.Add(_ctx.Settings.Template.Name + " folders");

        CopyPreview preview;
        try
        {
            preview = await _ctx.PreviewAsync(CopyRequest.FromSetup(setup, NameOrDefault()));
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or IOException)
        {
            Status = e.Message;
            HasStatus = true;
            StatusIsProblem = true;
            CanCopy = false;
            return;
        }
        if (version != _version) return; // a newer refresh started

        _preview = preview;
        var plan = preview.Plan;
        Cards.Clear();
        foreach (var card in _ctx.Monitor.Cards)
        {
            var items = plan.Items.Where(i => i.CardName == card.Name).ToList();
            var unrouted = plan.Unrouted.Contains(card);
            var included = items.Count > 0 || unrouted;
            var stat = items.Count > 0 ? $"{Format.Files(items.Count)} · {Format.Bytes(items.Sum(i => i.Source.Size))}"
                : unrouted ? "Choose its folder in More options"
                : setup.CardKeys is not null && !setup.CardKeys.Any(card.MatchesKey) ? "Not in this setup"
                : "Nothing for these dates";
            Cards.Add(new CardRow(card.Name, card.Profile?.Name ?? "Unknown device", stat, included, unrouted));
        }

        var storage = plan.Items.Count > 0 ? _ctx.CheckStorage(plan.TotalBytes) : null;
        CanCopy = plan.CanRun && storage?.Blocks != true;
        ButtonText = plan.Items.Count > 0 ? $"Copy now · {Format.Bytes(plan.TotalBytes)}" : "Copy now";
        (Status, HasStatus, StatusIsProblem) = _ctx.Monitor.Cards.Count == 0 ? ("Insert a card to start. ShootDrop watches for new cards.", true, false)
            : plan.Unrouted.Count > 0 ? ("An unknown card needs a folder. Open More options to choose one.", true, true)
            : storage?.Blocks == true ? (storage.Message, true, true)
            : plan.Items.Count == 0 ? ("Nothing recorded on these dates. Pick another setup or More options.", true, false)
            : ("", false, false);
    }

    partial void OnProjectNameChanged(string value)
    {
        _ctx.SetProjectName(value, EffectiveSetup().Date);
        ExistingNote = _ctx.ExistingProjectNote(value);
    }

    /// <summary>Shown under the name when it's a project that already exists: the copy adds to it.</summary>
    [ObservableProperty] private string _existingNote = "";

    /// <summary>The last projects copied into, as one-click names (a forgotten card goes into one of them).</summary>
    public ObservableCollection<string> RecentProjects { get; } = [];

    public bool HasRecentProjects => RecentProjects.Count > 0;

    [RelayCommand] private void UseRecent(string name) => ProjectName = name;

    private void LoadRecentProjects()
    {
        RecentProjects.Clear();
        foreach (var p in _ctx.RecentProjects()) RecentProjects.Add(p);
        OnPropertyChanged(nameof(HasRecentProjects));
        ExistingNote = _ctx.ExistingProjectNote(ProjectName);
    }

    private string NameOrDefault() => string.IsNullOrWhiteSpace(ProjectName) ? _ctx.DefaultNameFor(EffectiveSetup().Date) : ProjectName;

    private bool CanCopyNow() => CanCopy && !string.IsNullOrWhiteSpace(ProjectName);

    [RelayCommand(CanExecute = nameof(CanCopyNow))]
    private async Task CopyNowAsync()
    {
        var preview = await _ctx.PreviewAsync(CopyRequest.FromSetup(EffectiveSetup(), ProjectName.Trim()));
        if (!preview.Plan.CanRun || _ctx.CheckStorage(preview.Plan.TotalBytes).Blocks)
        {
            await RefreshAsync();
            return;
        }
        _ctx.Shell.GoCopying(preview);
    }

    [RelayCommand]
    private void MoreOptions() => _ctx.Shell.GoMain();

    [RelayCommand]
    private void OpenSettings() => _ctx.Shell.GoSettings();
}
