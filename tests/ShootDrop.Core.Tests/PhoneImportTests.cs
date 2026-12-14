using ShootDrop.Core.Autopilot;
using ShootDrop.Core.Cards;
using ShootDrop.Core.Phone;
using ShootDrop.Core.Settings;

namespace ShootDrop.Core.Tests;

/// <summary>iPhone import over USB: choosing what to bring in, and the staging "card" (Phone/PhoneImport.cs).</summary>
public class PhoneImportTests
{
    private static DateTime T(int day, int hour, int minute = 0) => new(2026, 11, day, hour, minute, 0, DateTimeKind.Local);

    private static PhoneClip Clip(string name, DateTime at, long size = 1000) =>
        new("iphone", $"{name}|{new DateTimeOffset(at).ToUnixTimeSeconds()}|{size}", name, size, at);

    [Fact]
    public void First_time_the_past_week_then_only_newer_clips()
    {
        var settings = new AppSettings();
        var clips = new[] { Clip("IMG_0.MOV", T(10, 10)), Clip("IMG_1.MOV", T(20, 10)), Clip("IMG_2.MOV", T(26, 9)), Clip("IMG_3.MOV", T(26, 18)) };

        // 10 Nov is more than a week before the newest video (26 Nov); 20 Nov is within it.
        Assert.Equal(new[] { "IMG_1.MOV", "IMG_2.MOV", "IMG_3.MOV" }, PhoneImport.SelectNew(clips, settings).Select(c => c.Name));

        settings.AutoCopiedUpTo[PhoneImport.CardName] = T(26, 9);
        Assert.Equal(new[] { "IMG_3.MOV" }, PhoneImport.SelectNew(clips, settings).Select(c => c.Name));
    }

    [Fact]
    public void Clips_with_the_same_name_are_told_apart_and_staged_ones_are_not_fetched_again()
    {
        var settings = new AppSettings();
        var a = Clip("IMG_1352.MOV", T(26, 9), 7_305_846);
        var b = Clip("IMG_1352.MOV", T(26, 11), 17_678);
        Assert.NotEqual(a.Id, b.Id);

        var staged = new HashSet<string> { "IMG_1352.MOV|7305846" };
        Assert.Equal(new[] { b.Id }, PhoneImport.SelectNew([a, b], settings, staged).Select(c => c.Id));
    }

    [Fact]
    public void Helper_lines_are_read_into_clips()
    {
        var c = PhoneImport.ParseClip("""{"device":"iphone","id":"IMG_1.MOV|1795000000|42","name":"IMG_1.MOV","size":42,"recorded":1795000000}""");
        Assert.NotNull(c);
        Assert.Equal(42, c!.Size);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1795000000).LocalDateTime, c.Recorded);
        Assert.Null(PhoneImport.ParseClip("""{"status":"locked"}"""));
        Assert.Null(PhoneImport.ParseClip("""{"id":"x","path":"/tmp/x","size":1}"""));
        Assert.Null(PhoneImport.ParseClip("not json"));
    }

    [Fact]
    public async Task Staged_iphone_clips_appear_as_a_card_go_to_Video_iPhone_and_staging_is_cleared()
    {
        using var tmp = new TempDir();
        var settings = new AppSettings { ProjectsRoot = Path.Combine(tmp.Path, "Projects") };
        var root = PhoneImport.StagingRoot(settings, tmp.Path);
        Assert.Equal(Path.Combine(tmp.Path, ".shootdrop-iphone"), root);

        var connected = false;
        var volumes = new StagingVolumeProvider(() => connected ? root : null);
        Assert.Empty(volumes.List()); // no iPhone plugged in: no card
        connected = true;
        Assert.Single(volumes.List()); // plugged in, nothing brought in yet: the card is there anyway, like an SD card

        var media = PhoneImport.PrepareCard(root);
        foreach (var (name, at) in new[] { ("IMG_0001.MOV", T(26, 9, 10)), ("IMG_0002.MOV", T(26, 9, 40)), ("IMG_0003.MOV", T(26, 19, 5)) })
        {
            var path = Path.Combine(media, name);
            await File.WriteAllBytesAsync(path, new byte[2048]);
            File.SetLastWriteTime(path, at);
        }

        var service = new ShootDropService(volumes, ProfileCatalog.BuiltIn(), new FixedClock());
        var card = Assert.Single(service.DetectCards(settings));
        Assert.Equal("apple-iphone", card.Profile?.Id);

        var auto = new AutoCopy(service);
        var p = auto.Propose(settings);
        Assert.Equal(new[] { "2026-11-26 0910", "2026-11-26 1905" }, p.Sessions.Select(s => s.DefaultName));

        var result = await service.RunAsync(auto.Preview(p, ["Fort", "Night walk"], new HashSet<int>(), settings), settings);
        Assert.Equal(3, result.Copied);
        Assert.Equal(2, Directory.GetFiles(Path.Combine(settings.ProjectsRoot, "Fort", "Video", "iPhone")).Length);

        PhoneImport.Clear(root);
        Assert.False(Directory.Exists(PhoneImport.CardFolder(root)));
        connected = false;
        Assert.Empty(volumes.List()); // unplugged: the card goes
    }

    [Fact]
    public void Clear_only_deletes_a_folder_marked_as_ShootDrop_staging()
    {
        using var tmp = new TempDir();
        var root = Path.Combine(tmp.Path, "staging");
        Directory.CreateDirectory(Path.Combine(PhoneImport.CardFolder(root), "DCIM"));
        PhoneImport.Clear(root);
        Assert.True(Directory.Exists(PhoneImport.CardFolder(root))); // no marker: not ours, left alone
    }

    [Fact]
    public void After_a_copy_only_the_copied_iPhone_clips_leave_the_staging_card()
    {
        using var tmp = new TempDir();
        var root = Path.Combine(tmp.Path, "staging");
        var media = PhoneImport.PrepareCard(root);
        var copied = Path.Combine(media, "IMG_0001.MOV");
        var leftOut = Path.Combine(media, "IMG_0002.MOV"); // another day: not part of this copy
        File.WriteAllText(copied, "a");
        File.WriteAllText(leftOut, "b");

        PhoneImport.RemoveCopied(root, [copied]);

        Assert.False(File.Exists(copied));
        Assert.True(File.Exists(leftOut));
        Assert.Single(Directory.GetFiles(media)); // the left-out clip waits on the iPhone card for the next copy

        PhoneImport.RemoveCopied(root, [leftOut, "/somewhere/else/IMG_0003.MOV"]);
        Assert.False(Directory.Exists(PhoneImport.CardFolder(root))); // all copied: the staged clips are gone
    }


    [Fact]
    public void Like_an_SD_card_the_iPhone_brings_in_the_videos_of_the_chosen_days()
    {
        PhoneClip Clip(string name, int day, int hour) => new("iPhone", name + "|id", name, 100, new DateTime(2026, 12, day, hour, 0, 0));
        var onPhone = new[] { Clip("IMG_1.MOV", 10, 9), Clip("IMG_2.MOV", 11, 18), Clip("IMG_3.MOV", 12, 11), Clip("IMG_4.MOV", 13, 23) };

        var yesterday = PhoneImport.SelectForDates(onPhone, new DateOnly(2026, 12, 12), new DateOnly(2026, 12, 12));
        Assert.Equal(new[] { "IMG_3.MOV" }, yesterday.Select(c => c.Name));

        var range = PhoneImport.SelectForDates(onPhone, new DateOnly(2026, 12, 10), new DateOnly(2026, 12, 12),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "IMG_2.MOV|100" }); // already on the staging card
        Assert.Equal(new[] { "IMG_1.MOV", "IMG_3.MOV" }, range.Select(c => c.Name));
    }

}
