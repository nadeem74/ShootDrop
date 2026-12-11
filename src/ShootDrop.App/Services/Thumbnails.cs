using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Avalonia.Media.Imaging;

namespace ShootDrop.App.Services;

/// <summary>
/// Clip thumbnails and Quick Look previews, so clips can be recognised by picture, not only by name like DJI_0001.MP4.
/// macOS: made by Quick Look (<c>qlmanage</c>), which only reads the clip; cached in a temp folder.
/// Elsewhere: no thumbnails, and Preview opens the clip in the default player.
/// </summary>
public static class Thumbnails
{
    private static readonly string Cache = Path.Combine(Path.GetTempPath(), "shootdrop-thumbs");
    private static readonly SemaphoreSlim Gate = new(2); // two at a time: cards are slow, the UI stays responsive

    public static async Task<Bitmap?> GetAsync(string file, int size = 192)
    {
        if (!OperatingSystem.IsMacOS()) return null;
        try
        {
            var info = new FileInfo(file);
            var key = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes($"{file}|{info.Length}|{info.LastWriteTimeUtc.Ticks}|{size}")));
            var png = Path.Combine(Cache, key + ".png");
            if (!File.Exists(png))
            {
                await Gate.WaitAsync().ConfigureAwait(false);
                try
                {
                    var work = Path.Combine(Cache, key);
                    Directory.CreateDirectory(work);
                    var psi = new ProcessStartInfo("qlmanage") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
                    foreach (var a in new[] { "-t", "-s", size.ToString(System.Globalization.CultureInfo.InvariantCulture), "-o", work, file }) psi.ArgumentList.Add(a);
                    using var p = Process.Start(psi);
                    if (p is null) return null;
                    using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                    try { await p.WaitForExitAsync(timeout.Token).ConfigureAwait(false); }
                    catch (OperationCanceledException) { try { p.Kill(); } catch (InvalidOperationException) { } return null; }
                    var made = Directory.EnumerateFiles(work, "*.png").FirstOrDefault();
                    if (made is null) return null;
                    File.Move(made, png, overwrite: true);
                    Directory.Delete(work, recursive: true);
                }
                finally
                {
                    Gate.Release();
                }
            }
            return new Bitmap(png);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException
                                     or System.ComponentModel.Win32Exception or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Opens a quick preview of the clip: Quick Look on macOS, the default player elsewhere.</summary>
    public static void Preview(string file)
    {
        try
        {
            if (OperatingSystem.IsMacOS())
            {
                var psi = new ProcessStartInfo("qlmanage") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
                psi.ArgumentList.Add("-p");
                psi.ArgumentList.Add(file);
                Process.Start(psi);
            }
            else
            {
                Process.Start(new ProcessStartInfo(file) { UseShellExecute = true });
            }
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
        }
    }
}
