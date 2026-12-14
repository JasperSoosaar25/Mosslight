using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Mosslight.Core;

namespace Mosslight;

internal sealed partial class Shell
{
    void Discover()
    {
        string[] kinds = ["mod", "modpack", "resourcepack", "shader"];
        var type = Combo(["Mods", "Modpacks", "Resource packs", "Shaders"], "Mods", "Content type");
        var query = new TextBox { PlaceholderText = "Search Modrinth", VerticalAlignment = VerticalAlignment.Center };
        var results = Stack(8);
        var hint = Text("Search by name or browse popular projects.", 13, 400, true);
        int request = 0;
        var token = lifetime.Token;
        var button = ButtonFor("Search", "\uE721", () => Search(0), true);
        Add(Row(query, button, type, 8), hint, results);
        query.KeyDown += (_, a) => { if (a.Key == Windows.System.VirtualKey.Enter) Search(0); };
        type.SelectionChanged += (_, _) => Search(0);
        async void Search(int offset)
        {
            int id = ++request;
            try
            {
                if (offset == 0) results.Children.Clear();
                else if (results.Children.Count > 0 && results.Children.Last() is Button) results.Children.RemoveAt(results.Children.Count - 1);
                string kind = kinds[type.SelectedIndex];
                var chosen = active;
                hint.Text = "Searching Modrinth…";
                var hits = await catalog.Search(query.Text, kind, chosen, offset, token);
                if (token.IsCancellationRequested || id != request) return;
                hint.Text = hits.Length == 0 ? "No more matches. Try a different query." :
                    kind == "modpack" ? "Modpacks open in Prism for review and import." :
                    chosen == null ? "Select an instance to install." : kind == "mod" && chosen.Loader == "Vanilla" ?
                    "Choose a modded instance to install mods." : "For " + chosen.Summary + "  ·  Sorted by downloads";
                int index = 0;
                foreach (var hit in hits)
                {
                    var detail = Text(hit.Description, 13, 400, true); detail.MaxLines = 3; detail.TextTrimming = TextTrimming.CharacterEllipsis;
                    var info = Stack(4, Text(hit.Title, 16, 600), Text($"by {hit.Author}  ·  {hit.Downloads:N0} downloads", 12, 400, true), detail);
                    var install = ButtonFor(kind == "modpack" ? "Import" : "Install", "\uE896", () => Run(() => Install(hit, kind, chosen, token)));
                    install.IsEnabled = kind == "modpack" || chosen != null && (kind != "mod" || chosen.Loader != "Vanilla");
                    var link = Small("Open project and dependencies", "\uE8A7", () => Open($"https://modrinth.com/{kind}/{Uri.EscapeDataString(hit.Slug)}"));
                    var c = Card(Row(info, Across(8, link, install)));
                    results.Children.Add(c); Animate(c, 8, Math.Min(6, index++) * 20);
                }
                if (hits.Length == 12) results.Children.Add(ButtonFor("Load more", "\uE70D", () => Search(offset + 12)));
            }
            catch (Exception e) { if (!token.IsCancellationRequested && id == request) hint.Text = "Search failed. " + e.Message; }
        }
        if (!checking) Search(0);
    }
    async Task Install(Project project, string kind, Instance? chosen, CancellationToken cancel)
    {
        Notice("Checking releases…");
        var file = await catalog.Latest(project.Id, kind, chosen, cancel);
        cancel.ThrowIfCancellationRequested();
        status.IsOpen = false;
        var (folder, extension) = kind switch
        {
            "mod" => ("mods", ".jar"),
            "shader" => ("shaderpacks", ".zip"),
            "resourcepack" => ("resourcepacks", ".zip"),
            _ => ("Imports", ".mrpack")
        };
        var destination = Path.Combine(kind == "modpack" ? data : chosen!.Game, folder);
        var info = Stack(9, Text(project.Title + "  ·  " + file.Version, 16, 600), Text(file.Name), Text("Destination  ·  " +
            (kind == "modpack" ? "Prism import" : chosen!.Name + " / " + folder)),
            Text("Only install content you trust. Mods can run code on your PC. Close Minecraft and disable older copies first.", 13));
        if (file.Dependencies.Length > 0)
        {
            info.Children.Add(Text("Required dependencies  ·  Install these separately", 14, 600));
            foreach (string dep in file.Dependencies)
            {
                var link = new HyperlinkButton { Content = "View " + dep + " on Modrinth", NavigateUri = new Uri("https://modrinth.com/mod/" + Uri.EscapeDataString(dep)) };
                info.Children.Add(link);
            }
        }
        if (!await Dialog("Review download", new ScrollViewer { Content = info, MaxHeight = 400 }, "Download")) return;
        if (kind != "modpack") Files.EnsureIdle(chosen!);
        Notice("Downloading and verifying " + file.Name + "…");
        var path = await catalog.Download(file, destination, extension, cancel);
        if (kind == "modpack") Start(library.Command(import: path));
        Notice(kind == "modpack" ? "Finish importing in Prism, then press F5." : "Installed " + file.Name);
    }
    void Mods(Instance i)
    {
        string folder = Path.Combine(i.Game, "mods");
        var mods = Files.Items(folder, false, ".jar", ".jar.disabled");
        Add(Row(Text(i.Summary, 14, 400, true), Across(8, Small("Open mods folder", "\uE8B7", () => { Directory.CreateDirectory(folder); Open(folder); }),
            ButtonFor("Find mods", "\uE721", () => Go("Discover"), true))));
        var filter = new TextBox { PlaceholderText = "Filter installed mods" };
        var list = Stack(6);
        void Fill()
        {
            list.Children.Clear();
            foreach (string path in mods.Where(m => Path.GetFileName(m).Contains(filter.Text, StringComparison.CurrentCultureIgnoreCase)))
            {
                bool on = path.EndsWith(".jar", StringComparison.OrdinalIgnoreCase);
                string name = Path.GetFileNameWithoutExtension(on ? path : path[..^9]);
                var toggle = Switch(on, name, _ => Guard(() =>
                {
                    try { Files.EnsureIdle(i); Files.Toggle(path); }
                    finally { Show(current); }
                }));
                list.Children.Add(Card(Row(Label(name, on ? "Enabled" : "Disabled"), toggle, Art("Shroom", 29)), 12));
            }
            if (list.Children.Count == 0) list.Children.Add(Text(mods.Length > 0 ? "No matching mods." : "No mods here yet. Use Discover to browse Modrinth."));
        }
        Fill(); filter.TextChanged += (_, _) => Fill();
        Add(filter, Text("Close Minecraft before changing mods. Disabled files stay in the folder.", 13, 400, true), list);
        if (i.Loader == "Vanilla") Add(Text("Vanilla can't load mod JARs. Create an instance with a mod loader.", 14, 600));
        Add(Section("Pack folders"));
        foreach (var (label, dir) in new[] { ("Resource packs", "resourcepacks"), ("Shaders", "shaderpacks") })
        {
            string target = Path.Combine(i.Game, dir);
            Add(Card(Row(Label(label, Files.Items(target, false, ".zip").Length + " ZIP files"), Small("Open " + label, "\uE8B7", () =>
            {
                Directory.CreateDirectory(target); Open(target);
            }))));
        }
    }
    void Worlds(Instance i)
    {
        var saves = Files.Worlds(i);
        var vault = Files.Vault(data, i);
        Add(Section("Local worlds", ButtonFor("Back up all", "\uE896", () => Backup(saves))));
        void Backup(string[] sources) => Run(async () =>
        {
            if (sources.Length == 0) { Notice("No worlds to back up."); return; }
            Notice("Backing up " + sources.Length + " world(s)…");
            await Task.Run(() => { foreach (var dir in sources) Files.Backup(data, i, dir); });
            if (active == i && current == "Worlds") Show(current);
            Notice("Backup complete. Restore a copy from the list below.");
        });
        if (saves.Length == 0) Add(Text("No local worlds found. Start a single-player game first."));
        foreach (string world in saves)
            Add(Card(Row(Label(Path.GetFileName(world), "Saved " + File.GetLastWriteTime(Path.Combine(world, "level.dat")).ToString("g")),
                Across(8, Small("Open world folder", "\uE8B7", () => Open(world)), ButtonFor("Back up", "\uE896", () => Backup([world]))), Art("Block", 36))));
        Add(Section("Backups", Small("Open backup folder", "\uE8B7", () => { Directory.CreateDirectory(vault); Open(vault); })),
            Text("Close Minecraft before making a backup. Restoring creates a new copy and leaves the original intact.", 13, 400, true));
        foreach (string file in Files.Items(vault, false, ".zip").OrderByDescending(File.GetLastWriteTime))
            Add(Card(Row(Label(Path.GetFileNameWithoutExtension(file), $"{new FileInfo(file).Length / 1048576d:N1} MB"),
                ButtonFor("Restore copy", "\uE777", () => Run(async () =>
                {
                    if (!await Dialog("Restore a copy?", Text(Path.GetFileName(file)), "Restore")) return;
                    Notice("Restoring…");
                    var path = await Task.Run(() => Files.RestoreCopy(i, file));
                    if (active == i && current == "Worlds") Show(current);
                    Notice("Restored as " + Path.GetFileName(path) + ". The in-game name may match the original.");
                })), Art("Chest", 34))));
    }
    void Gallery(Instance i)
    {
        string directory = Path.Combine(i.Game, "screenshots");
        var images = Files.Items(directory, false, ".png", ".jpg", ".jpeg").OrderByDescending(File.GetLastWriteTime).ToArray();
        Add(Row(Text(images.Length + " screenshots", 14, 400, true), ButtonFor("Open folder", "\uE8B7", () => { Directory.CreateDirectory(directory); Open(directory); })));
        if (images.Length == 0) Add(Card(Label("No screenshots yet", "Press F2 in Minecraft to capture a screenshot.")));
        var grid = Stack(10); Add(grid);
        int index = 0;
        var more = ButtonFor("Show more", "\uE70D", () => { }); Add(more);
        more.Click += (_, _) => Guard(Next);
        void Next()
        {
            int columns = narrow ? 2 : 3;
            int stop = Math.Min(images.Length, index + 24);
            while (index < stop)
            {
                Grid line = new() { ColumnSpacing = 10 };
                for (int col = 0; col < columns; col++)
                {
                    line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    if (index >= stop) continue;
                    string path = images[index++];
                    var bitmap = new BitmapImage { DecodePixelWidth = 480, UriSource = new Uri(path) };
                    var photo = new Image { Source = bitmap, Stretch = Stretch.UniformToFill, Height = 138 };
                    var tile = ButtonFor("View screenshot", "", () => Open(path));
                    Hint(tile, Path.GetFileName(path)); tile.Content = photo; tile.Padding = new Thickness(0);
                    tile.HorizontalAlignment = HorizontalAlignment.Stretch; tile.HorizontalContentAlignment = HorizontalAlignment.Stretch;
                    Grid.SetColumn(tile, col); Lift(tile); line.Children.Add(tile);
                }
                grid.Children.Add(line);
            }
            more.Visibility = index < images.Length ? Visibility.Visible : Visibility.Collapsed;
        }
        Next();
    }
    void Servers()
    {
        Add(Section("Saved servers", ButtonFor("Add server", "\uE710", () => Run(async () =>
        {
            var name = new TextBox { Header = "Name", MaxLength = 60 };
            var address = new TextBox { Header = "Server address", PlaceholderText = "play.example.org:25565" };
            if (!await Dialog("Add server", Stack(12, name, address), "Save")) return;
            var host = address.Text.Trim();
            if (!Library.ValidServer(host)) throw new ArgumentException("Enter a host and an optional port from 1 to 65535.");
            prefs.Servers.Add(new(name.Text.Trim().Length > 0 ? name.Text.Trim() : host, host)); Save(); Show(current);
        }), true)));
        if (prefs.Servers.Count == 0) Add(Card(Label("Your server list is empty", "Add a server to join it directly with your active instance.")));
        foreach (var server in prefs.Servers)
        {
            var join = ButtonFor("Join", "\uE768", () => { if (active != null) Play(active, server.Address); });
            join.IsEnabled = active != null;
            Add(Card(Row(Label(server.Name, server.Address), Across(8, join, Small("Remove server", "\uE74D", () => Run(async () =>
            {
                if (await Dialog("Remove server?", Text(server.Name), "Remove")) { prefs.Servers.Remove(server); Save(); Show(current); }
            }))), Icon("\uE968", 22))));
        }
    }
}
