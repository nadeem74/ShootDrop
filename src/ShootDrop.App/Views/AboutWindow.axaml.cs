using System.Diagnostics;
using System.Reflection;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ShootDrop.App.Views;

/// <summary>ShootDrop's own About window (app menu → About ShootDrop), replacing Avalonia's default one.</summary>
public partial class AboutWindow : Window
{
    private const string Repo = "https://github.com/nadeem74/ShootDrop";

    public AboutWindow()
    {
        InitializeComponent();
        var version = Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                      ?? Assembly.GetEntryAssembly()?.GetName().Version?.ToString() ?? "";
        var plus = version.IndexOf('+', StringComparison.Ordinal); // drop the build hash
        VersionText.Text = "Version " + (plus > 0 ? version[..plus] : version);
    }

    private static void Open(string url)
    {
        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
    }

    private void OnGitHub(object? sender, RoutedEventArgs e) => Open(Repo);
    private void OnIssues(object? sender, RoutedEventArgs e) => Open(Repo + "/issues");
    private void OnCoffee(object? sender, RoutedEventArgs e) => Open("https://buymeacoffee.com/thelocalguide");
}
