using System.Diagnostics;
using Avalonia.Threading;
using ShootDrop.App.ViewModels;
using ShootDrop.Core.Media;
using ShootDrop.Core.Phone;

namespace ShootDrop.App.Services;

/// <summary>
/// iPhone over USB (macOS). Watches for an iPhone being plugged in, brings its new videos into the staging "card",
/// then lets the normal card flow take over (the autopilot screen opens because a new card appeared).
/// Reading the phone only: nothing on it is changed or deleted.
/// </summary>
public sealed class PhoneService(ShootDropContext ctx, string settingsDirectory) : IDisposable
{
    private readonly IPhoneHelper? _helper = IPhoneHelper.Find();
    private Process? _watch;
    private bool _busy;
    private DateTime _startedUtc;

    /// <summary>
    /// True while an iPhone is plugged in. The "iPhone" card is shown only then: unplug the phone and it disappears
    /// like a card would. Videos already brought in stay staged, so plugging it in again doesn't fetch them twice.
    /// </summary>
    public bool Connected { get; private set; }

    private readonly DispatcherTimer _goneTimer = new() { Interval = TimeSpan.FromSeconds(15) };

    /// <summary>True when the helper is installed (macOS app bundle).</summary>
    public bool Available => _helper is not null;

    private string StagingRoot => PhoneImport.StagingRoot(ctx.Settings, settingsDirectory);

    public void Start()
    {
        // An iPhone already plugged in when ShootDrop starts (e.g. at login) is read too, quietly: its card appears in
        // the list like an SD card's would, but no window pops up for it.
        _startedUtc = DateTime.UtcNow;
        Log(_helper is null ? "helper missing: iPhone import not available" : "watching for iPhones");
        _goneTimer.Tick += (_, _) =>
        {
            _goneTimer.Stop();
            Connected = false;
            _listing = null; // another phone, or new videos, next time
            Log("gone for 15 s: card hidden");
            ctx.Monitor.Refresh(); // gone for good: hide the iPhone card
        };
        _watch = _helper?.Watch((added, device) => Dispatcher.UIThread.Post(() =>
        {
            Log($"{(added ? "added" : "removed")}: {device}");
            if (!added)
            {
                // An iPhone drops off USB for a moment when it locks, sleeps or asks "Trust this computer?", then
                // comes straight back. Only hide its card if it stays away, so the card doesn't flicker on and off.
                _goneTimer.Stop();
                _goneTimer.Start();
                return;
            }
            var wasAway = !Connected;
            _goneTimer.Stop();
            Connected = true;
            ctx.Monitor.Refresh(); // show the iPhone card now
            if (wasAway)
            {
                _listing = null;
                _ = BringInAsync(bringForward: DateTime.UtcNow - _startedUtc > TimeSpan.FromSeconds(10));
            }
        }));
    }

    /// <summary>The days the person is looking at (Today, Yesterday, picked dates…). Their iPhone videos are brought in.</summary>
    private DateRule? _wanted;

    /// <summary>Every video on the plugged-in iPhone (name, size, date), read once per plug-in. Reading the list is quick.</summary>
    private IReadOnlyList<PhoneClip>? _listing;

    private bool _again;

    /// <summary>
    /// The iPhone like an SD card: the screens call this with the dates they show, and the iPhone videos recorded on
    /// those days are brought in (if not already), so the iPhone card shows them like any card would.
    /// </summary>
    public void Want(DateRule dates)
    {
        _wanted = dates;
        if (Connected) _ = BringInAsync(bringForward: false);
    }

    /// <summary>Menu bar "Copy from iPhone": reads the phone again and opens the window.</summary>
    public Task ImportAsync(bool bringForward = true)
    {
        _listing = null;
        return BringInAsync(bringForward);
    }

    /// <summary>
    /// Brings in the iPhone videos the person needs: the ones recorded on the days on screen, plus anything new since
    /// the last iPhone copy (what the autopilot offers). Only what isn't staged yet is fetched. One run at a time;
    /// a request that arrives meanwhile runs right after.
    /// </summary>
    private async Task BringInAsync(bool bringForward)
    {
        if (_helper is null || ctx.Settings.ProjectsRoot.Length == 0)
        {
            Log($"can't read the iPhone (helper={_helper is not null}, projects folder set={ctx.Settings.ProjectsRoot.Length > 0})");
            return;
        }
        if (_busy)
        {
            _again = true;
            return;
        }
        Connected = true; // asked for: the helper finds out if it really is there
        _busy = true;
        if (bringForward) ctx.Background?.ShowWindow();
        try
        {
            do
            {
                _again = false;
                if (_listing is null)
                {
                    Say("Reading your iPhone…");
                    _listing = await _helper.ListAsync(() => Dispatcher.UIThread.Post(() =>
                    {
                        Say("Unlock your iPhone (and tap Trust if it asks) to copy its videos.");
                        ctx.Platform.Notify("ShootDrop", "Unlock your iPhone to copy its videos.");
                    }));
                    Log($"listed {_listing.Count} videos");
                    if (_listing.Count == 0)
                    {
                        Say("No videos found on the iPhone. Unlock it, tap Trust if asked, and try again.");
                        _listing = null; // read again next time
                        ctx.Monitor.Refresh();
                        return;
                    }
                }

                var root = StagingRoot;
                var staged = PhoneImport.Staged(root);
                var dates = _wanted ?? ctx.DateDraft ?? ctx.Settings.CurrentSetup.Date;
                var (from, to) = dates.Resolve(ctx.Today);
                var wanted = PhoneImport.SelectForDates(_listing, from, to, staged)
                    .Concat(PhoneImport.SelectNew(_listing, ctx.Settings, staged))
                    .DistinctBy(c => c.Id).OrderBy(c => c.Recorded).ToList();
                Log($"days {from:yyyy-MM-dd}..{to:yyyy-MM-dd}: {wanted.Count} to bring in, {staged.Count} already here");
                if (wanted.Count == 0)
                {
                    ctx.Monitor.Refresh();
                    continue;
                }

                var storage = ctx.CheckStorage(2 * wanted.Sum(c => c.Size)); // staged copy + project copy, same drive
                if (storage.Blocks)
                {
                    Say(storage.Message);
                    return;
                }

                var folder = PhoneImport.PrepareCard(root);
                var got = await _helper.DownloadAsync(wanted, folder,
                    (n, total) => Dispatcher.UIThread.Post(() => Say($"Bringing in iPhone videos: {n} of {total}…")));
                Log($"brought in {got} of {wanted.Count}");
                Say(got < wanted.Count ? $"{wanted.Count - got} iPhone video(s) couldn't be read; the rest are ready." : $"{got} iPhone video(s) ready.");
                ctx.Monitor.Refresh(); // the iPhone card shows them now
            }
            while (_again);
        }
        catch (InvalidOperationException e)
        {
            _listing = null;
            Log("error: " + e.Message);
            Say("iPhone: " + e.Message);
        }
        finally
        {
            _busy = false;
        }
    }

    /// <summary>Removes the staged clips that are now in projects; clips the copy left out stay for next time.</summary>
    public void RemoveCopied(IEnumerable<string> copiedSourcePaths)
    {
        PhoneImport.RemoveCopied(StagingRoot, copiedSourcePaths);
        ctx.Monitor.Refresh();
    }

    private void Say(string text) => ctx.Shell.ShowToast(text);

    /// <summary>
    /// A short iPhone diary (phone.log in the staging folder, next to the projects folder): what was seen and read,
    /// so "not detected" can be explained instead of guessed. Kept under 64 KB.
    /// </summary>
    private void Log(string line)
    {
        try
        {
            var root = StagingRoot;
            Directory.CreateDirectory(root);
            var path = Path.Combine(root, "phone.log");
            if (File.Exists(path) && new FileInfo(path).Length > 64 * 1024) File.Delete(path);
            File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {line}{Environment.NewLine}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    public void Dispose()
    {
        try { _watch?.Kill(); }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
        _watch?.Dispose();
    }
}
