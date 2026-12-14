using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Microsoft.UI.Xaml.Automation;
using Mosslight.Core;

namespace Mosslight;

internal sealed partial class Shell
{
    void Home()
    {
        var cozy = Switch(prefs.Cozy, "Cozy mode", on => Guard(() => { prefs.Cozy = on; Save(); Show("Home"); }));
        var greeting = Text(prefs.Cozy ? "Home  :3" : "Home", 28, 600);
        var right = Across(10, Text("Cozy mode", 14, 500), cozy);
        Add(Row(greeting, right));
        var scene = Art(prefs.Cozy ? "Honey" : Dark ? "Moonrise" : "Dawn");
        scene.Width = scene.Height = double.NaN;
        scene.Stretch = Stretch.UniformToFill;
        var hero = new Grid { Height = narrow ? 228 : 268, CornerRadius = new CornerRadius(10), Background = Ink(0xff0d1d2c) };
        hero.Children.Add(scene);
        if (narrow || Contrast) hero.Children.Add(new Border { Background = Ink(Contrast ? 0xe0000000 : 0x58000000) });
        var label = Text("JAVA EDITION", 12, 650);
        label.CharacterSpacing = 160; label.Foreground = Ink(0xffb7f4ca);
        var title = Text(active?.Name ?? "Mosslight", narrow ? 30 : 39, 650);
        title.Foreground = Ink(0xffffffff); title.TextWrapping = TextWrapping.NoWrap; title.TextTrimming = TextTrimming.CharacterEllipsis;
        string meta = active?.Summary ?? "Choose your first instance";
        var desc = Text(meta, narrow ? 14 : 15); desc.Foreground = Ink(0xffe6ecf6);
        var play = ButtonFor(active == null ? "Get started" : "Play", "\uE768", () =>
        {
            if (active != null) Play(active); else if (!File.Exists(library.Executable)) Go("Settings"); else Run(NewInstance);
        });
        play.MinWidth = 148; play.Height = 46;
        play.Background = Ink(prefs.Cozy ? 0xffffc98c : 0xff99ecb3); play.Foreground = Ink(0xff122923);
        play.BorderThickness = new Thickness(0, 0, 0, 3); play.BorderBrush = Ink(0x600c4025);
        play.CornerRadius = new CornerRadius(6);
        play.FontSize = 17;
        var actionText = Text(active == null ? "Get started" : "Play", 17, 650);
        play.Content = Across(9, Icon("\uE768", 17), actionText);
        Lift(play);
        var buttons = Across(10, play); buttons.Margin = new Thickness(0, 18, 0, 0);
        if (active != null)
        {
            var choose = Small("Switch instance", "\uE972", () => { });
            var menu = new MenuFlyout();
            foreach (var instance in instances)
            {
                var entry = new MenuFlyoutItem { Text = instance.Name };
                if (active == instance) entry.Icon = Icon("\uE73E");
                entry.Click += (_, _) => Guard(() => { Select(instance); Show("Home"); });
                menu.Items.Add(entry);
            }
            menu.Items.Add(new MenuFlyoutSeparator());
            var manage = new MenuFlyoutItem { Text = "Manage instances", Icon = Icon("\uE8A9") };
            manage.Click += (_, _) => Go("Instances");
            menu.Items.Add(manage); choose.Flyout = menu;
            choose.Width = 46; choose.Height = 46; choose.RequestedTheme = ElementTheme.Dark; choose.Background = Ink(0x99334051);
            buttons.Children.Add(choose);
        }
        var copy = Stack(4, label, title, desc, buttons);
        copy.HorizontalAlignment = HorizontalAlignment.Left; copy.MaxWidth = narrow ? 328 : 450;
        copy.Margin = new Thickness(narrow ? 24 : 34, 0, 18, 0);
        hero.Children.Add(copy);
        if (prefs.Cozy)
        {
            var friend = Across(6, Art("Sprout", 44), Text(":3", 19, 700));
            friend.RequestedTheme = ElementTheme.Dark;
            friend.HorizontalAlignment = HorizontalAlignment.Right; friend.VerticalAlignment = VerticalAlignment.Bottom;
            friend.Margin = new Thickness(0, 0, 28, 25);
            hero.Children.Add(friend); Animate(friend, -5, 0, true);
        }
        Add(hero, Section("Quick access"));
        var quick = new Grid { ColumnSpacing = 10, RowSpacing = 8 };
        void Tile(int col, string name, string art, string sub)
        {
            quick.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            var tile = ButtonFor(name, "", () => Go(name));
            tile.HorizontalAlignment = HorizontalAlignment.Stretch; tile.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            tile.Padding = new Thickness(narrow ? 10 : 17, 14, narrow ? 10 : 15, 14);
            tile.CornerRadius = new CornerRadius(8); tile.Background = Surface; tile.BorderBrush = Edge;
            tile.Content = narrow ? Stack(5, Art(art, 32), new TextBlock { Text = name, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center }) :
                Row(Label(name, sub), Icon("\uE76C", 12), Art(art, 38), 12);
            AutomationProperties.SetName(tile, name);
            Lift(tile); Grid.SetColumn(tile, col); quick.Children.Add(tile);
        }
        int count = active == null ? 0 : Files.Items(System.IO.Path.Combine(active.Game, "mods"), false, ".jar").Length;
        int saves = active == null ? 0 : Files.Worlds(active).Length;
        Tile(0, "Mods", "Shroom", count + " enabled");
        Tile(1, "Worlds", "Chest", saves == 1 ? "1 save" : saves + " saves");
        Tile(2, "Discover", "Crystal", "Modrinth");
        Add(quick, Section("Recent instances", ButtonFor("View all", "\uE72A", () => Go("Instances"))));
        if (instances.Count == 0) Empty();
        else foreach (var i in instances.Take(3)) Add(InstanceRow(i));
    }

    void Empty()
    {
        bool installed = File.Exists(library.Executable);
        Add(Card(Row(Label(installed ? "No instances found" : "Connect Prism Launcher",
            installed ? "Create one or import a modpack in Instances. Check the folders in Settings if you already have one." :
            "Mosslight uses Prism to sign in, manage Java and run the game."),
            ButtonFor(installed ? "Instances" : "Settings", "\uE72A", () => Go(installed ? "Instances" : "Settings")), Art("Sprout", 44))));
    }
    Border InstanceRow(Instance i)
    {
        bool fav = prefs.Favorites.Contains(i.Id);
        var pin = Small(fav ? "Unpin" : "Pin", fav ? "\uE735" : "\uE734", () =>
        {
            if (!prefs.Favorites.Add(i.Id)) prefs.Favorites.Remove(i.Id); Save(); Show(current);
        });
        if (fav) pin.Foreground = Accent;
        var more = Small("Instance options", "\uE712", () => { });
        MenuFlyout menu = new();
        void Item(string text, Action action)
        {
            var item = new MenuFlyoutItem { Text = text };
            item.Click += (_, _) => Guard(action); menu.Items.Add(item);
        }
        Item("Set as active", () => { Select(i); Go("Home"); });
        Item("Manage mods", () => { Select(i); Go("Mods"); });
        Item("Worlds and backups", () => { Select(i); Go("Worlds"); });
        Item("Open folder", () => Open(i.Folder));
        Item("Edit in Prism", () => Start(library.Command(i, edit: true)));
        more.Flyout = menu;
        var controls = Across(7, pin, narrow ? Small("Play", "\uE768", () => Play(i)) : ButtonFor("Play", "\uE768", () => Play(i)), more);
        var row = Row(Label(i.Name, i.Summary), controls, Art("Block", 43));
        if (!narrow)
        {
            var time = Across(7, Icon("\uE823", 14), Text(i.Playtime, 13));
            time.Margin = new Thickness(0, 0, 14, 0); time.Opacity = .75; controls.Children.Insert(0, time);
            Hint(time, "Last played · " + i.LastDate);
        }
        return Card(row, 14);
    }

    void InstancesPage()
    {
        var filter = new TextBox { PlaceholderText = "Search by name, loader or version", VerticalAlignment = VerticalAlignment.Center };
        var actions = Across(8, ButtonFor("Import", "\uE8B5", () => Run(Import)),
            ButtonFor("New instance", "\uE710", () => Run(NewInstance), true));
        if (narrow) Add(actions, filter); else Add(Row(filter, actions));
        var list = Stack(8);
        void Fill()
        {
            list.Children.Clear();
            foreach (var item in instances.Where(i => (i.Name + " " + i.Summary).Contains(filter.Text, StringComparison.CurrentCultureIgnoreCase))
                .OrderByDescending(i => prefs.Favorites.Contains(i.Id)))
                list.Children.Add(InstanceRow(item));
            if (list.Children.Count == 0) list.Children.Add(Text(instances.Count == 0 ?
                "Create a new instance or import a trusted .zip or .mrpack with Prism." : "No matches.", 14, 400, true));
        }
        filter.TextChanged += (_, _) => Fill();
        Fill(); Add(list);
        if (instances.Count == 0 && !File.Exists(library.Executable)) Empty();
    }
    async Task Import()
    {
        if (await Pick(".zip", ".mrpack") is string file)
        {
            Start(library.Command(import: file));
            Notice("Complete the import in Prism, then press F5 to refresh.");
        }
    }
    async Task NewInstance()
    {
        if (!File.Exists(library.Executable)) { Go("Settings"); Notice("Connect Prism Launcher first."); return; }
        var token = lifetime.Token;
        Notice("Loading available versions…");
        var builds = await catalog.Versions("Vanilla", null, token);
        status.IsOpen = false;
        var name = new TextBox { Header = "Instance name", PlaceholderText = "e.g. Sunday survival", MaxLength = 64 };
        var versions = Combo(builds.Where(v => v.Type == "release").Select(v => v.Version), "", "Minecraft version");
        versions.Header = "Minecraft version";
        var snapshots = new CheckBox { Content = "Include snapshots" };
        snapshots.Click += (_, _) =>
        {
            versions.ItemsSource = builds.Where(v => snapshots.IsChecked == true || v.Type == "release").Select(v => v.Version).ToArray();
            versions.SelectedIndex = 0;
        };
        var loader = Combo(Library.Loaders.Keys, "Vanilla", "Loader"); loader.Header = "Loader";
        var ram = Combo(["Prism default", "2 GB", "4 GB", "6 GB", "8 GB", "12 GB", "16 GB"], "Prism default", "Maximum memory");
        ram.Header = "Maximum memory";
        var body = Stack(10, name, versions, snapshots, loader, ram, Text("Prism downloads game files and handles your Microsoft account on first launch.", 13, 400, true));
        if (!await Dialog("New instance", new ScrollViewer { Content = body, MaxHeight = 410 }, "Continue")) return;
        if (versions.SelectedItem is not string game || loader.SelectedItem is not string kind) return;
        string version = "";
        if (kind != "Vanilla")
        {
            var options = await catalog.Versions(kind, game, token);
            if (kind is "Fabric" or "Quilt")
            {
                var games = await catalog.Versions("Intermediary", null, token);
                if (!games.Any(v => v.Version == game)) throw new InvalidOperationException("No intermediary mappings for this version.");
            }
            if (options.Length == 0) throw new IOException("No compatible loader builds found.");
            var choice = Combo(options.Select(o => o.Version), options.FirstOrDefault(o => o.Recommended)?.Version ?? "", "Loader version");
            if (!await Dialog(kind + " for " + game, choice, "Create")) return;
            version = (string)choice.SelectedItem;
        }
        var item = library.Create(name.Text, game, kind, version, new[] { 0, 2, 4, 6, 8, 12, 16 }[ram.SelectedIndex] * 1024);
        Select(item); Reload(); Go("Home"); Notice("Instance created. If Prism is already open, refresh its library before playing.");
    }
}
