using System.Diagnostics;
using Avalonia.Threading;
using ShootDrop.App.ViewModels;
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
            if (wasAway) _ = ImportAsync(bringForward: DateTime.UtcNow - _startedUtc > TimeSpan.FromSeconds(10));
        }));
    }

    /// <summary>Brings the iPhone's new videos in, then refreshes the cards so the autopilot screen opens.</summary>
    public async Task ImportAsync(bool bringForward = true)
    {
        if (_busy || _helper is null || ctx.Settings.ProjectsRoot.Length == 0)
        {
            Log($"import skipped (busy={_busy}, helper={_helper is not null}, projects folder set={ctx.Settings.ProjectsRoot.Length > 0})");
            return;
        }
        Connected = true; // asked for by hand: the helper finds out if it really is there
        _busy = true;
        if (bringForward) ctx.Background?.ShowWindow();
        try
        {
            Say("Reading your iPhone…");
            var clips = await _helper.ListAsync(() => Dispatcher.UIThread.Post(() =>
            {
                Say("Unlock your iPhone (and tap Trust if it asks) to copy its videos.");
                ctx.Platform.Notify("ShootDrop", "Unlock your iPhone to copy its videos.");
            }));
            var root = StagingRoot;
            var fresh = PhoneImport.SelectNew(clips, ctx.Settings, PhoneImport.Staged(root));
            Log($"listed {clips.Count} videos, {fresh.Count} new" + (ctx.Settings.AutoCopiedUpTo.TryGetValue(PhoneImport.CardName, out var since) ? $" (after {since:yyyy-MM-dd HH:mm})" : " (past week)"));
            if (fresh.Count == 0)
            {
                // Say why, so "nothing new" is never a mystery.
                Say(PhoneImport.Staged(root).Count > 0 ? "iPhone videos are ready to copy."
                    : clips.Count == 0 ? "No videos found on the iPhone. Unlock it, tap Trust if asked, and try again."
                    : ctx.Settings.AutoCopiedUpTo.TryGetValue(PhoneImport.CardName, out var mark)
                        ? $"Nothing new on the iPhone since {mark:d MMM, HH:mm} (the last iPhone copy). {clips.Count} videos on it in total."
                        : "Nothing new on the iPhone.");
                ctx.Monitor.Refresh();
                return;
            }

            var storage = ctx.CheckStorage(2 * fresh.Sum(c => c.Size)); // staged copy + project copy, same drive
            if (storage.Blocks)
            {
                Say(storage.Message);
                return;
            }

            var folder = PhoneImport.PrepareCard(root);
            var got = await _helper.DownloadAsync(fresh, folder,
                (n, total) => Dispatcher.UIThread.Post(() => Say($"Bringing in iPhone videos: {n} of {total}…")));
            Log($"brought in {got} of {fresh.Count}");
            if (got < fresh.Count) Say($"{fresh.Count - got} iPhone video(s) couldn't be read; the rest are ready.");
            ctx.Monitor.Refresh(); // the staging card appears → the autopilot screen opens
        }
        catch (InvalidOperationException e)
        {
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
