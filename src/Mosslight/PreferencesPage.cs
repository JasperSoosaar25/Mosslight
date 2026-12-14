using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Mosslight.Core;

namespace Mosslight;

internal sealed partial class Shell
{
    void Settings()
    {
        void Setting(string title, string detail, FrameworkElement control, string icon)
            => Add(Card(Row(Label(title, detail), control, Icon(icon, 19))));
        ToggleSwitch Toggle(bool value, string label, Action<bool> apply, bool render = false)
            => Switch(value, label, v => Guard(() => { apply(v); Save(); if (render) Show(current); }));
        Add(Section("Appearance"));
        var theme = Combo(["System", "Light", "Dark"], prefs.Theme, "Theme");
        theme.SelectionChanged += (_, _) => Guard(() => { prefs.Theme = (string)theme.SelectedItem; Save(); ApplyTheme(); Show(current); });
        Setting("Theme", "System follows your Windows app colors.", theme, "\uE790");
        Setting("Cozy mode  :3", "Warm tints, golden hour and a little sprout.",
            Toggle(prefs.Cozy, "Cozy mode", v => prefs.Cozy = v, true), "\uEB51");
        Setting("Reduce motion", "Windows animation preferences also apply.",
            Toggle(prefs.ReducedMotion, "Reduce motion", v => prefs.ReducedMotion = v), "\uE7FC");

        Add(Section("Launch"));
        Setting("Minimize after launch", "Keep Mosslight out of the way while you play.",
            Toggle(prefs.Minimize, "Minimize", v => prefs.Minimize = v), "\uE921");
        Setting("Back up before playing", "Archive every world first. Backups accumulate until you remove them.",
            Toggle(prefs.BackupOnLaunch, "Automatic backups", v => prefs.BackupOnLaunch = v), "\uE896");
        Setting("Account and Java", "Manage Microsoft sign-in, runtimes and global memory in Prism.",
            ButtonFor("Open Prism", "\uE8A7", () => Start(library.Command())), "\uE77B");
        if (active != null) Setting(active.Name, "Memory  ·  " + active.Memory, ButtonFor("Edit in Prism", "\uE70F",
            () => Start(library.Command(active, edit: true))), "\uE8A9");
        Add(Section("Prism connection", ButtonFor("Get Prism", "\uE8A7", () => Open("https://prismlauncher.org/download/windows/"))));
        var exe = new TextBox { Header = "Prism executable", Text = prefs.Executable, PlaceholderText = library.Executable };
        var folder = new TextBox { Header = "Data folder", Text = prefs.DataRoot, PlaceholderText = library.Root };
        var profile = new TextBox { Header = "Account profile (optional)", Text = prefs.Profile, PlaceholderText = "Use Prism's selected account" };
        Add(Card(Stack(12, Text("Leave fields empty for auto-detection. For portable installs use the folder containing prismlauncher.cfg.", 13, 400, true),
            Row(exe, Small("Browse for Prism", "\uE8B7", () => Run(async () => { if (await Pick(".exe") is string file) exe.Text = file; }))),
            folder, profile, ButtonFor("Apply connection", "\uE73E", () =>
            {
                string path = exe.Text.Trim().Trim('"'), dir = folder.Text.Trim().Trim('"');
                if (path.Length > 0 && (!File.Exists(path) || !Path.GetFileName(path).Equals("prismlauncher.exe", StringComparison.OrdinalIgnoreCase)))
                    throw new ArgumentException("Choose the installed prismlauncher.exe.");
                if (dir.Length > 0 && (!Path.IsPathFullyQualified(dir) || !Directory.Exists(dir)))
                    throw new ArgumentException("Choose an existing data folder.");
                prefs.DataRoot = dir; prefs.Executable = path; prefs.Profile = profile.Text.Trim();
                Save(); Reload(); Notice($"Detected {instances.Count} instance(s).");
            }, true))));
        Add(Section("About"), Card(Row(Label("Mosslight  0.1.0", "Unofficial Minecraft Java launcher. Not approved by or associated with Mojang or Microsoft."),
            ButtonFor("GitHub", "\uE8A7", () => Open("https://github.com/JasperSoosaar25/Mosslight")), Art("Sprout", 44))));
    }

    void Diagnostics()
    {
        void Line(string title, string message, bool ok)
        {
            var icon = Icon(ok ? "\uE73E" : "\uE7BA", 18);
            icon.Foreground = ok ? Accent : Ink(0xffdc8728);
            Add(Card(Row(Label(title, message), null, icon), 13));
        }
        Line("Prism Launcher", library.Executable, File.Exists(library.Executable));
        Line($"{instances.Count} readable instance(s)", library.Instances, instances.Count > 0);
        foreach (var warning in issues) Line("Library issue", warning, false);
        Line("Windows " + Environment.OSVersion.Version + "  ·  " + System.Runtime.InteropServices.RuntimeInformation.ProcessArchitecture,
            SystemBackdrop == null ? "Solid background" : "Mica available", true);
        Add(Card(Row(Label("Preferences and backups", data), Small("Open app data", "\uE8B7", () => Open(data)))));
        if (active != null)
        {
            Add(Section("Latest game log", Picker()));
            var output = new TextBox
            {
                Text = Files.ReadLog(active),
                IsReadOnly = true,
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap,
                Height = 256,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 12
            };
            ScrollViewer.SetVerticalScrollBarVisibility(output, ScrollBarVisibility.Auto);
            output.Loaded += (_, _) => output.Select(output.Text.Length, 0);
            Add(output, Text("Only the last 64 KB are shown. Logs can contain private information. Review before sharing.", 13, 400, true));
        }
        Add(Section("Keyboard shortcuts"), Card(Text("Ctrl + N    New instance\nCtrl + F    Discover\nCtrl + Enter    Play active instance\nF5    Refresh library")));
    }
}
