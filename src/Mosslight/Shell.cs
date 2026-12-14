using Microsoft.UI;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Composition.SystemBackdrops;
using Mosslight.Core;
using System.Diagnostics;
using Windows.Graphics;
using Windows.System;

namespace Mosslight;

internal sealed partial class Shell
{
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    static extern uint GetDpiForWindow(IntPtr window);
    internal int Pixels(int units) => (int)Math.Round(units * GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this)) / 96d);
    readonly Grid root = new();
    readonly NavigationView nav = new()
    {
        IsBackButtonVisible = NavigationViewBackButtonVisible.Collapsed,
        IsSettingsVisible = false,
        OpenPaneLength = 208,
        CompactModeThresholdWidth = 520,
        ExpandedModeThresholdWidth = 960,
        IsPaneToggleButtonVisible = false,
        IsTitleBarAutoPaddingEnabled = false,
        PaneDisplayMode = NavigationViewPaneDisplayMode.Auto
    };
    readonly StackPanel page = new() { Spacing = 12, VerticalAlignment = VerticalAlignment.Top, MaxWidth = 1280 };
    readonly ScrollViewer scroll = new() { HorizontalScrollMode = ScrollMode.Disabled, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
    readonly InfoBar status = new() { IsOpen = false, Margin = new Thickness(22, 10, 22, 6) };
    readonly Dictionary<string, NavigationViewItem> links = new();
    readonly List<string> issues = [];
    readonly string data;
    readonly bool checking;
    readonly Preferences prefs;
    Library library = null!;
    List<Instance> instances = [];
    Instance? active;
    string config => Path.Combine(data, "preferences.json");
    string current = "Home";
    bool narrow;
    bool ready;
    bool busy;
    bool loading;
    CancellationTokenSource lifetime = new();
    static readonly HttpClient http = Catalog.NewClient();
    readonly Catalog catalog = new(http);

    internal Shell(string path, bool check = false)
    {
        data = path;
        checking = check;
        Directory.CreateDirectory(data);
        try { prefs = Preferences.Read(config); }
        catch (Exception ex)
        {
            prefs = new();
            if (File.Exists(config)) File.Copy(config, config + "." + Guid.NewGuid() + ".bak");
            Notice("Preferences reset. A copy was saved. " + ex.Message, true);
        }
        Title = "Mosslight";
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "Mosslight.ico"));
        if (!checking && MicaController.IsSupported()) SystemBackdrop = new MicaBackdrop();
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.PreferredMinimumWidth = Pixels(580);
            presenter.PreferredMinimumHeight = Pixels(460);
        }
        var bounds = DisplayArea.Primary.WorkArea;
        int w = Math.Min(bounds.Width, Pixels(1180)), h = Math.Min(bounds.Height, Pixels(830));
        if (!check) AppWindow.MoveAndResize(new RectInt32(bounds.X + (bounds.Width - w) / 2, bounds.Y + (bounds.Height - h) / 2, w, h));
        ApplyTheme();
        root.RowDefinitions.Add(new() { Height = GridLength.Auto });
        root.RowDefinitions.Add(new() { Height = new GridLength(1, GridUnitType.Star) });
        var title = Across(10, Art("Sprout", 22), Text("Mosslight", 13, 600));
        title.Height = 46; title.Padding = new Thickness(16, 0, 0, 0);
        root.Children.Add(title);
        Grid.SetRow(nav, 1); root.Children.Add(nav);
        Content = root;
        if (AppWindowTitleBar.IsCustomizationSupported())
        {
            ExtendsContentIntoTitleBar = true;
            SetTitleBar(title);
        }
        void Link(string name, string icon, bool bottom = false)
        {
            var item = new NavigationViewItem { Content = name, Icon = Icon(icon, 17), Tag = name, Margin = new Thickness(0, 1, 0, 1) };
            links[name] = item;
            (bottom ? nav.FooterMenuItems : nav.MenuItems).Add(item);
        }
        Link("Home", "\uE80F"); Link("Instances", "\uE8A9"); Link("Discover", "\uE721");
        nav.MenuItems.Add(new NavigationViewItemSeparator());
        Link("Mods", "\uE74C"); Link("Worlds", "\uE774"); Link("Servers", "\uE968"); Link("Screenshots", "\uEB9F");
        Link("Diagnostics", "\uE9D9", true); Link("Settings", "\uE713", true);
        nav.SelectionChanged += (_, args) => { if (ready && args.SelectedItem is NavigationViewItem { Tag: string name }) Show(name); };
        nav.DisplayModeChanged += (_, args) => nav.IsPaneToggleButtonVisible = args.DisplayMode != NavigationViewDisplayMode.Expanded;
        nav.SelectedItem = links[current];
        Grid content = new();
        content.RowDefinitions.Add(new() { Height = GridLength.Auto });
        content.RowDefinitions.Add(new() { Height = new GridLength(1, GridUnitType.Star) });
        content.Children.Add(status);
        scroll.Content = page; Grid.SetRow(scroll, 1); content.Children.Add(scroll); nav.Content = content;
        scroll.SizeChanged += (_, args) =>
        {
            bool small = args.NewSize.Width < 700;
            if (ready && small != narrow) { narrow = small; Show(current); }
        };
        root.ActualThemeChanged += (_, _) => { if (ready) Show(current); };
        root.Loaded += (_, _) =>
        {
            if (ready) return;
            narrow = scroll.ActualWidth < 700;
            ready = true; Reload();
        };
        Closed += (_, _) => lifetime.Cancel();
        Shortcut(VirtualKey.F5, VirtualKeyModifiers.None, Reload);
        Shortcut(VirtualKey.N, VirtualKeyModifiers.Control, () => Run(NewInstance));
        Shortcut(VirtualKey.F, VirtualKeyModifiers.Control, () => Go("Discover"));
        Shortcut(VirtualKey.Enter, VirtualKeyModifiers.Control, () => { if (active != null) Play(active); });
    }
    void Shortcut(VirtualKey key, VirtualKeyModifiers modifiers, Action action)
    {
        var k = new KeyboardAccelerator { Key = key, Modifiers = modifiers };
        k.Invoked += (_, a) => { a.Handled = true; Guard(action); };
        root.KeyboardAccelerators.Add(k);
    }
    void Save() => prefs.Save(config);
    void ApplyTheme() => root.RequestedTheme = prefs.Theme switch
    {
        "Light" => ElementTheme.Light,
        "Dark" => ElementTheme.Dark,
        _ => ElementTheme.Default
    };
    void Notice(string text, bool error = false)
    {
        status.Message = text;
        status.Severity = error ? InfoBarSeverity.Warning : InfoBarSeverity.Informational;
        status.IsOpen = true;
    }
    void Guard(Action action)
    {
        try { action(); } catch (Exception e) { Notice(e.Message, true); }
    }
    async void Run(Func<Task> work)
    {
        if (busy) { Notice("Finish the current operation first."); return; }
        busy = true;
        try { await work(); }
        catch (OperationCanceledException) { Notice("Operation canceled or timed out."); }
        catch (Exception e) { Notice(e.Message, true); }
        finally { busy = false; }
    }
    void Reload()
    {
        issues.Clear();
        try { library = Library.Locate(prefs); instances = library.Scan(issues); }
        catch (Exception e) { library = Library.Locate(new()); instances = []; issues.Add(e.Message); }
        active = instances.Find(i => i.Id == prefs.Selected) ?? instances.FirstOrDefault();
        Show(current);
        if (issues.Count > 0) Notice(issues[0], true);
    }
    void Go(string target)
    {
        if (current == target) Show(target);
        else nav.SelectedItem = links[target];
    }
    void Show(string target)
    {
        if (loading) return;
        loading = true;
        try
        {
            current = target;
            lifetime.Cancel(); lifetime.Dispose(); lifetime = new();
            page.Children.Clear();
            page.Margin = narrow ? new Thickness(17, 18, 17, 28) : new Thickness(30, 22, 30, 36);
            root.Background = Contrast ? Surface : prefs.Cozy ? Ink(Dark ? 0xff251f21 : 0xfff8eee3) :
                SystemBackdrop == null ? Ink(Dark ? 0xff202020 : 0xfff3f3f3) : Ink(0x00000000);
            if (AppWindowTitleBar.IsCustomizationSupported())
            {
                AppWindow.TitleBar.ButtonBackgroundColor = Colors.Transparent;
                AppWindow.TitleBar.ButtonForegroundColor = Dark ? Colors.White : Colors.Black;
            }
            if (target == "Home") Home();
            else
            {
                bool choose = active != null && target is "Discover" or "Mods" or "Worlds" or "Servers" or "Screenshots";
                Add(Row(Text(target, 28, 600), choose ? Picker() : Small("Refresh (F5)", "\uE72C", Reload)));
                switch (target)
                {
                    case "Instances": InstancesPage(); break;
                    case "Settings": Settings(); break;
                    case "Diagnostics": Diagnostics(); break;
                    case "Discover": Discover(); break;
                    case "Servers": Servers(); break;
                    default:
                        if (active == null) Empty();
                        else if (target == "Mods") Mods(active);
                        else if (target == "Worlds") Worlds(active);
                        else Gallery(active);
                        break;
                }
            }
            scroll.ChangeView(null, 0, null, true);
            for (int i = 0; i < Math.Min(8, page.Children.Count); i++) Animate(page.Children[i], 10, Math.Min(120, i * 28));
        }
        catch (Exception e) { Notice(e.Message, true); }
        finally { loading = false; }
    }
    void Add(params UIElement[] parts) { foreach (var part in parts) page.Children.Add(part); }
    void Start(ProcessStartInfo psi)
    {
        if (checking) throw new InvalidOperationException("External process blocked during UI verification.");
        Process.Start(psi)?.Dispose();
    }
    void Open(string path)
    {
        if (!Directory.Exists(path) && !File.Exists(path) && !path.StartsWith("https://", StringComparison.Ordinal))
            throw new IOException("This path doesn't exist yet. Launch the instance first.");
        Start(new ProcessStartInfo(path) { UseShellExecute = true });
    }
    void Select(Instance instance)
    {
        prefs.Selected = instance.Id; active = instance; Save();
    }
    ComboBox Picker()
    {
        var picker = Combo(instances.Select(i => i.Name), active?.Name ?? "", "Active instance");
        picker.Width = narrow ? 160 : 218;
        picker.SelectedIndex = active == null ? -1 : instances.IndexOf(active);
        picker.SelectionChanged += (_, _) =>
        {
            if (picker.SelectedIndex < 0 || picker.SelectedIndex >= instances.Count) return;
            var chosen = instances[picker.SelectedIndex];
            if (active != chosen) Guard(() => { Select(chosen); Show(current); });
        };
        return picker;
    }
    DateTime lastPlay;
    void Play(Instance i, string? server = null) => Run(async () =>
    {
        if (DateTime.UtcNow - lastPlay < TimeSpan.FromSeconds(4)) return;
        var cmd = library.Command(i, server, prefs.Profile);
        if (prefs.BackupOnLaunch)
        {
            Notice("Backing up worlds before launch…");
            await Task.Run(() => { foreach (var w in Files.Worlds(i)) Files.Backup(data, i, w); });
        }
        Start(cmd); lastPlay = DateTime.UtcNow;
        Select(i);
        Notice($"Launch sent to Prism for {i.Name}.");
        if (prefs.Minimize && AppWindow.Presenter is OverlappedPresenter p) p.Minimize();
    });
}
