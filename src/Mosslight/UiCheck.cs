using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using Mosslight.Core;

namespace Mosslight;

// Integration harness. Only the explicit --verify-ui entry point creates sample data.
internal static class UiCheck
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    static Shell? window;
    public static async void Run()
    {
        string output = Path.GetFullPath("artifacts/verification");
        Directory.CreateDirectory(output);
        string log = Path.Combine(output, "result.txt");
        File.WriteAllText(log, "Starting\n");
        string scratch = Directory.CreateTempSubdirectory("Mosslight-").FullName;
        try
        {
            var prefs = new Preferences { DataRoot = scratch, Theme = "Dark", ReducedMotion = true };
            var lib = Library.Locate(prefs);
            Instance i = lib.Create("Meadowcraft", "1.21.4", "Fabric", "0.16.10", 4096);
            lib.Create("Survival", "1.21.4", "Vanilla", "", 0);
            File.AppendAllText(Path.Combine(i.Folder, "instance.cfg"), "totalTimePlayed=28900\nlastLaunchTime=1735670000000\n");
            Directory.CreateDirectory(Path.Combine(i.Game, "mods"));
            File.WriteAllText(Path.Combine(i.Game, "mods", "Sample.jar.disabled"), "");
            Directory.CreateDirectory(Path.Combine(i.Game, "saves", "Hillside"));
            File.WriteAllText(Path.Combine(i.Game, "saves", "Hillside", "level.dat"), "sample");
            prefs.Favorites.Add(i.Id);
            prefs.Servers.Add(new("Meadowcraft", "example.org"));
            prefs.Save(Path.Combine(scratch, "preferences.json"));
            window = new Shell(scratch, true);
            window.AppWindow.IsShownInSwitchers = false;
            window.AppWindow.MoveAndResize(new RectInt32(-24000, -24000, window.Pixels(1180), window.Pixels(830)));
            int cloak = 1;
            var hwnd = WinRT.Interop.WindowNative.GetWindowHandle(window);
            if (DwmSetWindowAttribute(hwnd, 13, ref cloak, sizeof(int)) != 0)
                throw new InvalidOperationException("Cannot cloak test window.");
            window.AppWindow.Show(false);
            await Task.Delay(750);
            await window.Verify(output, log);
            File.AppendAllText(log, "PASS\n");
            Environment.ExitCode = 0;
        }
        catch (Exception e)
        {
            File.AppendAllText(log, e.ToString());
            Environment.ExitCode = 1;
        }
        finally
        {
            window?.Close();
            Directory.Delete(scratch, true);
            Application.Current.Exit();
        }
    }
}

internal sealed partial class Shell
{
    internal async Task Verify(string output, string log)
    {
        if (!checking || !ready || active?.Name != "Meadowcraft") throw new Exception("Test library did not load.");
        async Task Capture(string name)
        {
            await Task.Delay(230);
            root.UpdateLayout();
            if (status.IsOpen) throw new Exception(current + " failed: " + status.Message);
            if (page.Children.Count < 2 || page.ActualWidth < 300) throw new Exception("Empty page " + current);
            File.AppendAllText(log, $"{name} {root.ActualWidth} x {root.ActualHeight} · {page.Children.Count} sections\n");
            var image = new RenderTargetBitmap();
            await image.RenderAsync(root);
            byte[] pixels = (await image.GetPixelsAsync()).ToArray();
            if (pixels.Length == 0 || pixels.All(p => p == 0)) throw new Exception("Blank render.");
            using var stream = new InMemoryRandomAccessStream();
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
            encoder.SetPixelData(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied,
                (uint)image.PixelWidth, (uint)image.PixelHeight, 96, 96, pixels);
            await encoder.FlushAsync();
            stream.Seek(0);
            using var file = File.Create(Path.Combine(output, name + ".png"));
            await stream.AsStreamForRead().CopyToAsync(file);
        }
        foreach (string name in links.Keys) { Go(name); await Capture(name); }
        prefs.Theme = "Light"; ApplyTheme(); Go("Home"); await Capture("Light");
        prefs.Cozy = true; Show("Home"); await Capture("Cozy");
        AppWindow.Resize(new SizeInt32(Pixels(620), Pixels(510))); await Capture("Small");
        prefs.DataRoot = Path.Combine(data, "empty"); Reload(); await Capture("Empty");
        prefs.Theme = "System"; ApplyTheme();
        prefs.ReducedMotion = false;
        prefs.DataRoot = data;
        Reload(); await Task.Delay(700); await Capture("Motion");
        if (root.RequestedTheme != ElementTheme.Default) throw new Exception("System theme failed.");
    }
}
