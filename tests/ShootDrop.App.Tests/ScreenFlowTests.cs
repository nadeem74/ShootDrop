using Avalonia.Headless.XUnit;
using ShootDrop.App.ViewModels;

namespace ShootDrop.App.Tests;

/// <summary>
/// Everyday flows, driven the way a person clicks through them. Each test is one thing that broke (or could
/// break) in real use: "I typed a name, went to Review, came back, and it was blank."
/// Today is Wed 9 Dec 2026; the fake POCKET card has a clip on 7 Dec and two shoots today.
/// </summary>
public sealed class ScreenFlowTests
{
    private static async Task<MainPageViewModel> OpenMoreOptions(Harness h, bool waitForFiles = true)
    {
        h.Shell.GoMain();
        var main = Assert.IsType<MainPageViewModel>(h.Shell.Current);
        if (waitForFiles) await Harness.Until(() => main.CanReview);
        return main;
    }

    private static async Task<ReviewPageViewModel> GoToReview(Harness h, MainPageViewModel main)
    {
        await main.ReviewCommand.ExecuteAsync(null);
        await Harness.Until(() => h.Shell.Current is ReviewPageViewModel);
        return (ReviewPageViewModel)h.Shell.Current!;
    }

    [AvaloniaFact]
    public async Task Name_typed_on_the_first_screen_shows_in_more_options_and_back()
    {
        using var h = new Harness();
        h.Shell.GoReady();
        var ready = Assert.IsType<ReadyPageViewModel>(h.Shell.Current);

        ready.ProjectName = "Goa trip";
        var main = await OpenMoreOptions(h);
        Assert.Equal("Goa trip", main.ProjectName);

        h.Shell.GoReady();
        Assert.Same(ready, h.Shell.Current);
        Assert.Equal("Goa trip", ready.ProjectName);
    }

    [AvaloniaFact]
    public async Task Name_typed_in_more_options_survives_review_and_back()
    {
        using var h = new Harness();
        h.Shell.GoReady();
        var main = await OpenMoreOptions(h);
        main.ProjectName = "Food walk";

        var review = await GoToReview(h, main);
        review.BackCommand.Execute(null);

        Assert.Same(main, h.Shell.Current);
        Assert.Equal("Food walk", main.ProjectName);
    }

    [AvaloniaFact]
    public async Task Cards_and_file_types_ticked_in_more_options_survive_review_and_back()
    {
        using var h = new Harness();
        var main = await OpenMoreOptions(h);
        main.Photos = !main.Photos;
        var photos = main.Photos;
        var selected = main.Cards.Select(c => c.IsSelected).ToList();

        var review = await GoToReview(h, main);
        review.BackCommand.Execute(null);

        Assert.Equal(photos, main.Photos);
        Assert.Equal(selected, main.Cards.Select(c => c.IsSelected).ToList());
    }

    [AvaloniaFact]
    public async Task Dates_picked_on_the_first_screen_carry_to_more_options_and_back()
    {
        using var h = new Harness();
        h.Shell.GoReady();
        var ready = (ReadyPageViewModel)h.Shell.Current!;
        ready.DateIndex = 2; // Yesterday (no clips then, so Review stays off: don't wait for it)

        var main = await OpenMoreOptions(h, waitForFiles: false);
        Assert.Equal(1, main.DateIndex); // Yesterday in More options' list

        main.DateIndex = 2; // Last 3 days
        h.Shell.GoReady();
        Assert.Equal(3, ready.DateIndex); // Last 3 days in the first screen's list
    }

    [AvaloniaFact]
    public async Task Date_name_follows_the_dates_until_a_name_is_typed()
    {
        using var h = new Harness();
        h.Shell.GoReady();
        var ready = (ReadyPageViewModel)h.Shell.Current!;

        ready.DateIndex = 2; // Yesterday
        await Harness.Until(() => ready.ProjectName == "8 Dec 2026");

        ready.ProjectName = "Market";
        ready.DateIndex = 1; // Today: a typed name stays
        Assert.Equal("Market", ready.ProjectName);
    }

    [AvaloniaFact]
    public async Task Timeline_names_and_ticks_survive_review_and_back()
    {
        using var h = new Harness();
        var main = await OpenMoreOptions(h);
        main.TimelineOn = true;
        await Harness.Until(() => main.Sessions.Count >= 2);

        main.Sessions[0].Name = "Breakfast";
        main.Sessions[^1].Included = false;
        var count = main.Sessions.Count;
        await Harness.Until(() => main.CanReview);

        var review = await GoToReview(h, main);
        review.BackCommand.Execute(null);
        await Harness.Until(() => main.CanReview);

        Assert.True(main.TimelineOn);
        Assert.Equal(count, main.Sessions.Count);
        Assert.Equal("Breakfast", main.Sessions[0].Name);
        Assert.False(main.Sessions[^1].Included);
    }

    [AvaloniaFact]
    public async Task After_a_copy_the_next_copy_starts_fresh()
    {
        using var h = new Harness();
        var main = await OpenMoreOptions(h);
        main.ProjectName = "First shoot";
        main.DateIndex = 2; // Last 3 days
        await Harness.Until(() => main.CanReview);

        var review = await GoToReview(h, main);
        await review.StartCopyCommand.ExecuteAsync(null);
        await Harness.Until(() => h.Shell.Current is DonePageViewModel, timeoutMs: 20000);

        var done = (DonePageViewModel)h.Shell.Current!;
        Assert.True(done.Success);
        Assert.True(Directory.Exists(Path.Combine(h.Ctx.Settings.ProjectsRoot, "First shoot")));
        Assert.Null(h.Ctx.ProjectNameDraft);
        Assert.Null(h.Ctx.DateDraft);

        done.NewCopyCommand.Execute(null);
        var ready = Assert.IsType<ReadyPageViewModel>(h.Shell.Current);
        Assert.NotEqual("First shoot", ready.ProjectName);
        Assert.Equal(0, ready.DateIndex);
    }

    [AvaloniaFact]
    public async Task A_copy_never_changes_the_card()
    {
        using var h = new Harness();
        var card = Path.Combine(h.Root, "cards", "POCKET");
        string Snapshot() => string.Join("\n", Directory.EnumerateFiles(card, "*", SearchOption.AllDirectories).Order()
            .Select(f => $"{f}|{new FileInfo(f).Length}|{File.GetLastWriteTimeUtc(f):O}"));
        var before = Snapshot();

        var main = await OpenMoreOptions(h);
        var review = await GoToReview(h, main);
        await review.StartCopyCommand.ExecuteAsync(null);
        await Harness.Until(() => h.Shell.Current is DonePageViewModel, timeoutMs: 20000);

        Assert.Equal(before, Snapshot());
    }

    [AvaloniaFact]
    public async Task Review_shows_the_name_that_was_typed()
    {
        using var h = new Harness();
        h.Shell.GoReady();
        ((ReadyPageViewModel)h.Shell.Current!).ProjectName = "Cafe review";
        var main = await OpenMoreOptions(h);

        var review = await GoToReview(h, main);

        Assert.Contains("Cafe review", review.Title);
    }

    [AvaloniaFact]
    public async Task A_saved_setup_can_be_deleted_and_undone_and_the_first_screen_follows()
    {
        using var h = new Harness();
        h.Shell.GoReady();
        var ready = (ReadyPageViewModel)h.Shell.Current!;
        var main = await OpenMoreOptions(h);
        main.NewSetupName = "Market day";
        main.SaveSetupCommand.Execute(null);
        Assert.Contains(main.Setups, c => c.Name == "Market day");

        main.Setups.First(c => c.Name == "Market day").RemoveCommand.Execute(null);
        Assert.DoesNotContain(main.Setups, c => c.Name == "Market day");
        Assert.Null(h.Ctx.Settings.FindSetup("Market day"));
        h.Shell.GoReady();
        Assert.DoesNotContain("Market day", ready.SetupNames);

        h.Shell.GoMain();
        main.Setups.First().RemoveCommand.Execute(null); // delete "Shoot day", then change our mind
        Assert.Equal("Undo", h.Shell.ToastAction);
        h.Shell.ToastActCommand.Execute(null);
        Assert.NotNull(h.Ctx.Settings.FindSetup("Shoot day"));
        Assert.Contains(main.Setups, c => c.Name == "Shoot day");
    }


    [AvaloniaFact]
    public async Task The_top_Copy_now_follows_the_timeline_groups_and_their_names()
    {
        using var h = new Harness();
        var main = await OpenMoreOptions(h);
        main.TimelineOn = true;
        await Harness.Until(() => main.Sessions.Count == 2); // today: a morning and an evening shoot

        main.Sessions[0].Name = "Breakfast";
        main.Sessions[1].Name = "Night walk";
        await Harness.Until(() => main.QuickButton == "Review 2 projects" && main.QuickCanCopy);

        await main.QuickCopyCommand.ExecuteAsync(null);
        await Harness.Until(() => h.Shell.Current is ReviewPageViewModel);

        var review = (ReviewPageViewModel)h.Shell.Current!;
        Assert.Contains("2 projects", review.Title);
        Assert.Equal(new[] { "Breakfast", "Night walk" }, review.Parts.Select(p => p.OriginalName));
    }


    [AvaloniaFact]
    public async Task Naming_a_group_turns_on_one_project_per_group()
    {
        using var h = new Harness();
        var main = await OpenMoreOptions(h);
        main.TimelineOn = true;
        await Harness.Until(() => main.Sessions.Count == 2);
        main.TimelineOn = false; // the box is off, as it was for Nadeem

        main.Sessions[1].Name = "Churros";
        Assert.True(main.TimelineOn); // the name is used, not ignored

        var review = await GoToReview(h, main);
        Assert.Contains("2 projects", review.Title);
        Assert.Contains(review.Parts, p => p.OriginalName == "Churros");
    }


    [AvaloniaFact]
    public async Task A_forgotten_card_can_be_added_to_the_project_just_copied()
    {
        using var h = new Harness();
        var main = await OpenMoreOptions(h);
        main.ProjectName = "Fort trip";
        main.DateIndex = 2; // Last 3 days
        await Harness.Until(() => main.CanReview);
        var review = await GoToReview(h, main);
        await review.StartCopyCommand.ExecuteAsync(null);
        await Harness.Until(() => h.Shell.Current is DonePageViewModel, timeoutMs: 20000);

        var done = (DonePageViewModel)h.Shell.Current!;
        Assert.True(done.CanAddMore);
        done.AddMoreCommand.Execute(null);

        var ready = Assert.IsType<ReadyPageViewModel>(h.Shell.Current);
        Assert.Equal("Fort trip", ready.ProjectName); // same project
        Assert.Equal(3, ready.DateIndex);             // same dates (Last 3 days)
        Assert.NotEmpty(ready.ExistingNote);          // says it adds to the existing project
        Assert.Equal("Fort trip", ready.RecentProjects.First());
    }

    [AvaloniaFact]
    public async Task Picking_a_recent_project_fills_the_name()
    {
        using var h = new Harness();
        var root = h.Ctx.Settings.ProjectsRoot;
        Directory.CreateDirectory(Path.Combine(root, "Churros"));
        File.WriteAllText(Path.Combine(root, "Churros", ShootDrop.Core.Copying.CopyReport.FileName), "# ShootDrop copy");

        var main = await OpenMoreOptions(h);
        Assert.Contains("Churros", main.RecentProjects);
        main.UseRecentCommand.Execute("Churros");

        Assert.Equal("Churros", main.ProjectName);
        Assert.NotEmpty(main.ExistingNote);
    }

}
