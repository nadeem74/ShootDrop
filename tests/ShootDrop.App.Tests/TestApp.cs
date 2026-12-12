using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;
using ShootDrop.App.Services;
using ShootDrop.App.ViewModels;
using ShootDrop.Core;
using ShootDrop.Core.Cards;
using ShootDrop.Core.Settings;

[assembly: AvaloniaTestApplication(typeof(ShootDrop.App.Tests.TestApp))]

namespace ShootDrop.App.Tests;

/// <summary>A plain Avalonia app on the headless platform: no window server, no menu bar, no login item.</summary>
public sealed class TestApp : Application
{
    public override void Initialize() => Styles.Add(new FluentTheme());

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<TestApp>().UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

/// <summary>Today is Wed 9 Dec 2026, noon, in the tests.</summary>
public sealed class TestClock : TimeProvider
{
    public static readonly DateTime Now = new(2026, 12, 9, 12, 0, 0, DateTimeKind.Local);
    public override DateTimeOffset GetUtcNow() => new DateTimeOffset(Now).ToUniversalTime();
}

/// <summary>Does nothing; records what the app asked for.</summary>
public sealed class FakePlatform : IPlatform
{
    public List<string> Opened { get; } = [];
    public Task<string?> PickFolderAsync(string title) => Task.FromResult<string?>(null);
    public void OpenFolder(string path) => Opened.Add(path);
    public Task<bool> EjectAsync(string volumePath) => Task.FromResult(true);
    public long? FreeBytes(string path) => 1L << 40;
    public void Notify(string title, string text) { }
}

/// <summary>
/// The app wired up like App.axaml.cs does, around a temp folder with fake cards:
/// POCKET with clips on 7 Dec and two shoots today (morning, evening).
/// </summary>
public sealed class Harness : IDisposable
{
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "sd-app-" + Guid.NewGuid().ToString("N")[..8]);
    public ShootDropContext Ctx { get; }
    public ShellViewModel Shell { get; }
    public FakePlatform Platform { get; } = new();

    public Harness()
    {
        var cards = Path.Combine(Root, "cards");
        AddClip(cards, "POCKET/DCIM/DJI_001/DJI_0001.MP4", new DateTime(2026, 12, 7, 10, 0, 0));
        AddClip(cards, "POCKET/DCIM/DJI_001/DJI_0002.MP4", new DateTime(2026, 12, 9, 9, 15, 0));
        AddClip(cards, "POCKET/DCIM/DJI_001/DJI_0003.MP4", new DateTime(2026, 12, 9, 9, 40, 0));
        AddClip(cards, "POCKET/DCIM/DJI_001/DJI_0004.MP4", new DateTime(2026, 12, 9, 18, 30, 0));
        AddClip(cards, "POCKET/DCIM/DJI_001/DJI_0005.MP4", new DateTime(2026, 12, 9, 19, 0, 0));
        var settings = new AppSettings { ProjectsRoot = Path.Combine(Root, "Projects") };
        var store = new SettingsStore(Path.Combine(Root, "settings", "settings.json"));
        var volumes = new FolderVolumeProvider(Path.Combine(cards, "POCKET"));
        var service = new ShootDropService(volumes, ProfileCatalog.BuiltIn(), new TestClock());
        var monitor = new CardMonitor(service, settings, volumes);
        Ctx = new ShootDropContext(service, store, settings, Platform, monitor);
        Shell = new ShellViewModel(Ctx);
        monitor.Refresh();
    }

    private static void AddClip(string root, string relative, DateTime when)
    {
        var path = Path.Combine(root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, new byte[4096]);
        File.SetLastWriteTime(path, when);
    }

    /// <summary>Lets queued UI work and background previews finish until <paramref name="done"/> is true.</summary>
    public static async Task Until(Func<bool> done, int timeoutMs = 5000)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (!done())
        {
            if (sw.ElapsedMilliseconds > timeoutMs) throw new TimeoutException("The screen didn't get there in time.");
            Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            await Task.Delay(20);
        }
        Avalonia.Threading.Dispatcher.UIThread.RunJobs();
    }

    public void Dispose()
    {
        Ctx.Monitor.Dispose();
        try { Directory.Delete(Root, recursive: true); } catch (IOException) { }
    }
}
