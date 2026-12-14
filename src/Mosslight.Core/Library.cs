using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Mosslight.Core;

public record Server(string Name, string Address);
public class Preferences
{
    public string Executable { get; set; } = "";
    public string DataRoot { get; set; } = "";
    public string InstanceFolder { get; set; } = "";
    public string Selected { get; set; } = "";
    public string Profile { get; set; } = "";
    public string Theme { get; set; } = "System";
    public bool Cozy { get; set; }
    public bool ReducedMotion { get; set; }
    public bool Minimize { get; set; }
    public bool BackupOnLaunch { get; set; }
    public HashSet<string> Favorites { get; set; } = [];
    public List<Server> Servers { get; set; } = [];

    public static Preferences Read(string file)
    {
        if (!File.Exists(file)) return new();
        var p = JsonSerializer.Deserialize<Preferences>(File.ReadAllText(file));
        if (p?.Favorites == null || p.Servers == null || p.InstanceFolder == null ||
            p.Executable == null || p.DataRoot == null || p.Profile == null ||
            p.Servers.Any(s => s?.Name == null || s.Address == null))
            throw new InvalidDataException("Preferences are incomplete.");
        return p;
    }
    public void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string temp = file + "." + Guid.NewGuid() + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, file, true);
    }
}

public record Instance(string Folder, string Name, string Version, string Loader, string LoaderVersion,
    long Seconds, long LastPlayed, string Memory)
{
    public string Id => Path.GetFileName(Folder);
    public string Game => Path.Combine(Folder, Directory.Exists(Path.Combine(Folder, ".minecraft")) ? ".minecraft" : "minecraft");
    public string Summary => $"Minecraft {Version}  ·  {Loader} {LoaderVersion}".Trim();
    public string Playtime => Seconds switch
    {
        <= 0 => "New",
        < 60 => "< 1 min",
        < 3600 => $"{Seconds / 60} min",
        _ => $"{Seconds / 3600} h {Seconds / 60 % 60} min"
    };
    public string LastDate => LastPlayed is > 0 and < 253402300800000 ?
        DateTimeOffset.FromUnixTimeMilliseconds(LastPlayed).ToLocalTime().ToString("d MMM yyyy") : "Never played";
}

public record Library(string Executable, string Root, string Instances, bool Portable)
{
    public static readonly Dictionary<string, string> Loaders = new()
    {
        ["Vanilla"] = "net.minecraft",
        ["Fabric"] = "net.fabricmc.fabric-loader",
        ["NeoForge"] = "net.neoforged",
        ["Forge"] = "net.minecraftforge",
        ["Quilt"] = "org.quiltmc.quilt-loader"
    };
    public static Dictionary<string, string> Ini(string file)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(file)) return result;
        foreach (var line in File.ReadLines(file))
        {
            int k = line.IndexOf('=');
            if (k > 0) result[line[..k].Trim()] = line[(k + 1)..].Trim().Trim('"').Replace(@"\\", @"\");
        }
        return result;
    }
    public static Library Locate(Preferences prefs)
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string[] paths = [Path.Combine(local,"Programs","PrismLauncher","prismlauncher.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"PrismLauncher","prismlauncher.exe"),
            Path.Combine(local,"PrismLauncher","prismlauncher.exe")];
        string exe = string.IsNullOrWhiteSpace(prefs.Executable) ? paths.FirstOrDefault(File.Exists) ?? paths[0] : prefs.Executable;
        var dir = Path.GetDirectoryName(exe) ?? "";
        bool portable = File.Exists(Path.Combine(dir, "portable.txt")) || File.Exists(Path.Combine(dir, "prismlauncher.cfg"));
        string root = prefs.DataRoot.Length > 0 ? prefs.DataRoot : portable ? dir : Path.Combine(roaming, "PrismLauncher");
        string relative = Ini(Path.Combine(root, "prismlauncher.cfg")).GetValueOrDefault("InstanceDir", "instances");
        string instances = prefs.InstanceFolder.Length > 0 ? prefs.InstanceFolder : Path.GetFullPath(relative, root);
        return new(exe, root, instances, portable || prefs.DataRoot.Length > 0);
    }
    public List<Instance> Scan(List<string> issues)
    {
        var items = new List<Instance>();
        if (!Directory.Exists(Instances)) return items;
        foreach (var dir in Directory.EnumerateDirectories(Instances))
        {
            if (Path.GetFileName(dir).StartsWith(".mosslight-")) continue;
            try
            {
                string cfg = Path.Combine(dir, "instance.cfg");
                if (!File.Exists(cfg)) continue;
                var values = Ini(cfg);
                using var pack = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "mmc-pack.json")));
                var parts = pack.RootElement.GetProperty("components").EnumerateArray()
                    .ToDictionary(e => e.GetProperty("uid").GetString()!, e => e.TryGetProperty("version", out var v) ? v.GetString() ?? "" : "");
                string loader = Loaders.Keys.Skip(1).FirstOrDefault(k => parts.ContainsKey(Loaders[k])) ?? "Vanilla";
                long Number(string key) => long.TryParse(values.GetValueOrDefault(key), out var n) ? Math.Max(0, n) : 0;
                string mem = bool.TryParse(values.GetValueOrDefault("OverrideMemory"), out var custom) && custom ?
                    Number("MaxMemAlloc") + " MB" : "Prism default";
                items.Add(new(dir, values.GetValueOrDefault("name", Path.GetFileName(dir)), parts["net.minecraft"],
                    loader, loader == "Vanilla" ? "" : parts[Loaders[loader]], Number("totalTimePlayed"), Number("lastLaunchTime"), mem));
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException or
                KeyNotFoundException or ArgumentException or InvalidOperationException)
            {
                issues.Add($"{Path.GetFileName(dir)} couldn't be read ({e.GetType().Name}).");
            }
        }
        return items.OrderByDescending(i => i.LastPlayed).ThenBy(i => i.Name).ToList();
    }

    public static bool ValidServer(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Length > 260 || value.StartsWith('-') ||
            !Regex.IsMatch(value, @"\A(?:[A-Za-z0-9._-]+|\[[0-9a-fA-F:]+\])(?::\d{1,5})?\z")) return false;
        return Uri.TryCreate("http://" + value, UriKind.Absolute, out var uri) && uri.Port is > 0 and <= 65535;
    }
    public ProcessStartInfo Command(Instance? instance = null, string? server = null, string profile = "", bool edit = false, string? import = null)
    {
        if (!File.Exists(Executable) || !Path.GetFileName(Executable).Equals("prismlauncher.exe", StringComparison.OrdinalIgnoreCase))
            throw new FileNotFoundException("Choose prismlauncher.exe in Settings first.");
        var psi = new ProcessStartInfo(Executable) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(Executable)! };
        void Add(string flag, string value) { psi.ArgumentList.Add(flag); psi.ArgumentList.Add(value); }
        if (Portable) Add("--dir", Root);
        if (import != null)
        {
            if (!File.Exists(import) || Path.GetExtension(import).ToLowerInvariant() is not (".zip" or ".mrpack"))
                throw new InvalidDataException("Choose a local .zip or .mrpack file.");
            Add("--import", Path.GetFullPath(import));
        }
        else if (instance != null)
        {
            if (!Directory.Exists(instance.Folder) || !Path.GetFullPath(Path.Combine(Instances, instance.Id))
                    .Equals(Path.GetFullPath(instance.Folder), StringComparison.OrdinalIgnoreCase))
                throw new DirectoryNotFoundException("Refresh your library to find this instance.");
            Add(edit ? "--show" : "--launch", instance.Id);
            if (!edit && server != null)
            {
                if (!ValidServer(server)) throw new ArgumentException("Enter a server host and optional port.");
                Add("--server", server);
            }
            if (!edit && profile.Trim().Length > 0) Add("--profile", profile.Trim());
        }
        return psi;
    }

    public Instance Create(string name, string game, string loader, string build, int memory)
    {
        name = name.Trim();
        if (!Files.SafeName(name) || name.Length > 64 || name.Contains('=') || name.Contains('"') || name.StartsWith('.'))
            throw new ArgumentException("Use a folder-safe name of 1–64 characters.");
        if (!Loaders.ContainsKey(loader) || !Files.SafeName(game) || (loader != "Vanilla" && !Files.SafeName(build)))
            throw new ArgumentException("Choose a game and compatible loader version.");
        if (memory != 0 && memory is < 1024 or > 65536) throw new ArgumentException("Choose between 1 and 64 GB.");
        string final = Path.Combine(Instances, name);
        if (Directory.Exists(final)) throw new IOException("An instance with this name already exists.");
        Directory.CreateDirectory(Instances);
        string stage = Path.Combine(Instances, ".mosslight-" + Guid.NewGuid());
        var parts = new List<object> { new { uid = "net.minecraft", version = game, important = true } };
        if (loader is "Fabric" or "Quilt") parts.Add(new { uid = "net.fabricmc.intermediary", version = game, dependencyOnly = true });
        if (loader != "Vanilla") parts.Add(new { uid = Loaders[loader], version = build });
        try
        {
            Directory.CreateDirectory(Path.Combine(stage, "minecraft"));
            string cfg = $"[General]\nInstanceType=OneSix\nname={name}\niconKey=default\n";
            if (memory > 0) cfg += $"OverrideMemory=true\nMinMemAlloc=512\nMaxMemAlloc={memory}\n";
            File.WriteAllText(Path.Combine(stage, "instance.cfg"), cfg);
            File.WriteAllText(Path.Combine(stage, "mmc-pack.json"), JsonSerializer.Serialize(new { components = parts, formatVersion = 1 }));
            Directory.Move(stage, final);
        }
        finally { if (Directory.Exists(stage)) Directory.Delete(stage, true); }
        return new(final, name, game, loader, loader == "Vanilla" ? "" : build, 0, 0, memory > 0 ? memory + " MB" : "Prism default");
    }
}
