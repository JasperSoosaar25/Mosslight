using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Mosslight.Core;

public static class Files
{
    public static bool SafeName(string name) =>
        !string.IsNullOrWhiteSpace(name) && name == name.Trim() && !name.EndsWith('.') &&
        !name.Any(c => char.IsControl(c) || "<>:\"/\\|?*".Contains(c)) &&
        !Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM[1-9¹²³]|LPT[1-9¹²³])\s*(\.|$)", RegexOptions.IgnoreCase);

    public static void CheckLink(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Linked folders and files can't be modified here.");
    }
    public static string[] Items(string folder, bool directories = false, params string[] endings)
    {
        if (!Directory.Exists(folder)) return [];
        return (directories ? Directory.EnumerateDirectories(folder) : Directory.EnumerateFiles(folder))
            .Where(f => endings.Length == 0 || endings.Any(e => f.EndsWith(e, StringComparison.OrdinalIgnoreCase)))
            .OrderBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase).ToArray();
    }
    public static string[] Worlds(Instance i) => Items(Path.Combine(i.Game, "saves"), true)
        .Where(d => File.Exists(Path.Combine(d, "level.dat"))).ToArray();

    public static void EnsureIdle(Instance i)
    {
        foreach (var world in Worlds(i))
        {
            var file = Path.Combine(world, "session.lock");
            if (!File.Exists(file)) continue;
            try
            {
                using var stream = File.Open(file, FileMode.Open, FileAccess.Read, FileShare.None);
                _ = stream.ReadByte();
            }
            catch (IOException) { throw new IOException("Close the world in Minecraft first."); }
        }
    }
    public static string Toggle(string path)
    {
        CheckLink(path);
        string target = path.EndsWith(".jar.disabled", StringComparison.OrdinalIgnoreCase) ? path[..^9] :
            path.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) ? path + ".disabled" :
            throw new ArgumentException("Only local mod JARs can be toggled.");
        File.Move(path, target);
        return target;
    }
    public static string Vault(string data, Instance i)
    {
        var key = SHA256.HashData(Encoding.UTF8.GetBytes(i.Folder.ToUpperInvariant()));
        return Path.Combine(data, "Backups", Convert.ToHexString(key)[..16]);
    }
    public static string Backup(string data, Instance i, string world)
    {
        if (!Worlds(i).Contains(world, StringComparer.OrdinalIgnoreCase)) throw new IOException("World missing.");
        CheckLink(world);
        EnsureIdle(i);
        var vault = Vault(data, i);
        Directory.CreateDirectory(vault);
        var temp = Path.Combine(vault, Guid.NewGuid() + ".partial");
        var zip = Path.Combine(vault, $"{Path.GetFileName(world)} - {DateTime.Now:yyyy-MM-dd HH-mm-ss-fff}.zip");
        void Add(ZipArchive archive, string dir)
        {
            foreach (var path in Directory.EnumerateFileSystemEntries(dir))
            {
                CheckLink(path);
                if (Directory.Exists(path)) { Add(archive, path); continue; }
                if (Path.GetFileName(path).Equals("session.lock", StringComparison.OrdinalIgnoreCase)) continue;
                archive.CreateEntryFromFile(path, Path.GetRelativePath(world, path).Replace('\\', '/'), CompressionLevel.Fastest);
            }
        }
        try
        {
            using (var archive = ZipFile.Open(temp, ZipArchiveMode.Create)) Add(archive, world);
            using (var archive = ZipFile.OpenRead(temp))
                if (archive.GetEntry("level.dat") == null) throw new IOException("World data missing.");
            File.Move(temp, zip);
            return zip;
        }
        finally { File.Delete(temp); }
    }

    public static string RestoreCopy(Instance i, string zip)
    {
        EnsureIdle(i);
        var saves = Path.Combine(i.Game, "saves");
        Directory.CreateDirectory(saves);
        CheckLink(saves);
        var temp = Path.Combine(saves, ".mosslight-" + Guid.NewGuid());
        var target = Path.Combine(saves, "Restored " + DateTime.Now.ToString("yyyy-MM-dd HH-mm-ss-fff"));
        using var archive = ZipFile.OpenRead(zip);
        if (archive.GetEntry("level.dat") == null) throw new InvalidDataException("This backup has no level.dat.");
        long total = 0;
        foreach (var entry in archive.Entries)
        {
            if (entry.FullName.TrimEnd('/').Split('/').Any(s => !SafeName(s)) ||
                (total = checked(total + entry.Length)) > 64L * 1024 * 1024 * 1024)
                throw new InvalidDataException("Unsafe path or backup larger than 64 GB.");
        }
        try
        {
            archive.ExtractToDirectory(temp);
            Directory.Move(temp, target);
            return target;
        }
        finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
    }
    public static string ReadLog(Instance i)
    {
        string log = Path.Combine(i.Game, "logs", "latest.log");
        if (!File.Exists(log)) return "No log yet. Start this instance to create one.";
        using var stream = File.Open(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        stream.Position = Math.Max(0, stream.Length - 64000);
        using var reader = new StreamReader(stream);
        string text = reader.ReadToEnd();
        if (stream.Length > 64000) text = text[(text.IndexOf('\n') + 1)..];
        return Regex.Replace(text, @"(?i)((?:accessToken|sessionId|Authorization|Bearer|refresh_token)[""'\s=:]+)\S+", "$1[hidden]");
    }
}
