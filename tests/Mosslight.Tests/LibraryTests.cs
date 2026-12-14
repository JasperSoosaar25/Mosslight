using System.IO.Compression;
using Mosslight.Core;
using Xunit;

namespace Mosslight.Tests;

public sealed class LibraryTests : IDisposable
{
    readonly string temp = Directory.CreateTempSubdirectory("Mosslight.Test-").FullName;
    readonly Preferences prefs;
    readonly Library lib;
    public LibraryTests()
    {
        prefs = new Preferences { DataRoot = temp, Executable = Path.Combine(temp, "prismlauncher.exe") };
        File.WriteAllText(prefs.Executable, "test fixture");
        lib = Library.Locate(prefs);
    }
    public void Dispose() => Directory.Delete(temp, true);
    Instance Create() => lib.Create("Moss grove", "1.21.4", "Fabric", "0.16.10", 4096);

    [Fact]
    public void SystemThemeAndNoAutomaticWritesByDefault()
    {
        var p = Preferences.Read(Path.Combine(temp, "missing.json"));
        Assert.Equal("System", p.Theme);
        Assert.False(p.BackupOnLaunch);
        Assert.Empty(Directory.GetDirectories(temp));
    }
    [Fact]
    public void PreferencesSurviveRestart()
    {
        string file = Path.Combine(temp, "profile.json");
        prefs.Cozy = true; prefs.Servers.Add(new("Home", "localhost")); prefs.Favorites.Add("Moss"); prefs.Save(file);
        prefs.ReducedMotion = true; prefs.Save(file);
        var saved = Preferences.Read(file);
        Assert.True(saved.Cozy && saved.ReducedMotion);
        Assert.Equal("localhost", Assert.Single(saved.Servers).Address);
        Assert.Contains("Moss", saved.Favorites);
    }
    [Theory]
    [InlineData("Fabric")]
    [InlineData("Quilt")]
    [InlineData("Vanilla")]
    [InlineData("NeoForge")]
    [InlineData("Forge")]
    public void InstancesRoundTrip(string loader)
    {
        var i = lib.Create("Üks sõber", "1.21.4", loader, "1.0", 2048);
        var found = Assert.Single(lib.Scan([]));
        Assert.Equal(loader, found.Loader);
        Assert.Equal(i, found);
        Assert.Equal("2048 MB", found.Memory);
    }
    [Fact]
    public void BadConfigDoesNotHideHealthyInstances()
    {
        var i = Create(); var bad = lib.Create("Broken", "1", "Vanilla", "", 0);
        File.WriteAllText(Path.Combine(bad.Folder, "mmc-pack.json"), "!");
        List<string> errors = [];
        Assert.Equal(i, Assert.Single(lib.Scan(errors)));
        Assert.Single(errors);
    }
    [Fact]
    public void OldGameFolderAndPlaytime()
    {
        var i = Create(); Directory.Move(i.Game, Path.Combine(i.Folder, ".minecraft"));
        File.AppendAllText(Path.Combine(i.Folder, "instance.cfg"), "totalTimePlayed=7260\nlastLaunchTime=9999999999999999\n");
        var old = Assert.Single(lib.Scan([]));
        Assert.EndsWith(".minecraft", old.Game);
        Assert.Equal("2 h 1 min", old.Playtime);
        Assert.Equal("Never played", old.LastDate);
    }
    [Fact]
    public void DuplicateDoesNotOverwrite()
    {
        var original = Create();
        Assert.Throws<IOException>(() => Create());
        Assert.Equal(original, Assert.Single(lib.Scan([])));
    }
    [Theory]
    [InlineData("../bad")]
    [InlineData("C:bad")]
    [InlineData("CON")]
    [InlineData("NUL.txt")]
    [InlineData("foo.")]
    [InlineData("a\nb")]
    [InlineData("a=b")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData("a|b")]
    [InlineData("")]
    public void InvalidInstanceNameRejected(string name) =>
        Assert.Throws<ArgumentException>(() => lib.Create(name, "1.21", "Vanilla", "", 0));

    [Fact]
    public void NoShellInterpolation()
    {
        var i = Create();
        var psi = lib.Command(i, "localhost:25565", "tester & more");
        Assert.False(psi.UseShellExecute);
        Assert.Equal(new[] { "--dir", temp, "--launch", "Moss grove", "--server", "localhost:25565", "--profile", "tester & more" }, psi.ArgumentList);
        Assert.Contains("--show", lib.Command(i, edit: true).ArgumentList);
    }
    [Theory]
    [InlineData("localhost", true)]
    [InlineData("play.example.org:25565", true)]
    [InlineData("[::1]:25565", true)]
    [InlineData("127.0.0.1", true)]
    [InlineData("--launch", false)]
    [InlineData("host:65536", false)]
    [InlineData("host:0", false)]
    [InlineData("a & b", false)]
    [InlineData("host/abc", false)]
    [InlineData("", false)]
    public void ServerAddressValidation(string host, bool valid) => Assert.Equal(valid, Library.ValidServer(host));

    [Fact]
    public void ToggleNeverOverwrites()
    {
        string jar = Path.Combine(temp, "good.jar"); File.WriteAllText(jar, "mod");
        string off = Files.Toggle(jar); Assert.EndsWith(".jar.disabled", off);
        File.WriteAllText(jar, "collision");
        Assert.Throws<IOException>(() => Files.Toggle(off));
        File.Delete(jar); Assert.Equal(jar, Files.Toggle(off));
        Assert.Equal("mod", File.ReadAllText(jar));
    }
    string World(Instance i)
    {
        var path = Path.Combine(i.Game, "saves", "Valley");
        Directory.CreateDirectory(Path.Combine(path, "region")); File.WriteAllText(Path.Combine(path, "level.dat"), "abc");
        File.WriteAllText(Path.Combine(path, "region", "r.1.1.mca"), "blocks");
        File.WriteAllText(Path.Combine(path, "session.lock"), "lock"); return path;
    }
    [Fact]
    public void BackupRoundTripDoesNotOverwriteNewData()
    {
        var i = Create(); string world = World(i);
        var zip = Files.Backup(temp, i, world);
        File.WriteAllText(Path.Combine(world, "level.dat"), "changed");
        var restored = Files.RestoreCopy(i, zip);
        Assert.Equal("abc", File.ReadAllText(Path.Combine(restored, "level.dat")));
        Assert.Equal("blocks", File.ReadAllText(Path.Combine(restored, "region", "r.1.1.mca")));
        Assert.Equal("changed", File.ReadAllText(Path.Combine(world, "level.dat")));
        Assert.False(File.Exists(Path.Combine(restored, "session.lock")));
        Assert.Equal(2, Files.Worlds(i).Length);
    }
    [Fact]
    public void LockedWorldCannotBeArchived()
    {
        var i = Create(); string world = World(i);
        using var locked = File.Open(Path.Combine(world, "session.lock"), FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.Throws<IOException>(() => Files.Backup(temp, i, world));
    }
    [Theory]
    [InlineData("../escape")]
    [InlineData("C:/put")]
    [InlineData("a/../bad")]
    [InlineData("aux.txt")]
    [InlineData("hidden:stream")]
    public void RestoreRejectsUnsafeEntries(string name)
    {
        string zip = Path.Combine(temp, "evil.zip"); var i = Create();
        using (var file = ZipFile.Open(zip, ZipArchiveMode.Create)) { file.CreateEntry("level.dat"); file.CreateEntry(name); }
        Assert.Throws<InvalidDataException>(() => Files.RestoreCopy(i, zip));
        Assert.Empty(Files.Worlds(i));
    }
    [Fact]
    public void LogMasksCommonTokenFields()
    {
        var i = Create(); Directory.CreateDirectory(Path.Combine(i.Game, "logs"));
        File.WriteAllText(Path.Combine(i.Game, "logs", "latest.log"), "accessToken=secret-123\nworld loaded");
        string text = Files.ReadLog(i);
        Assert.DoesNotContain("secret-123", text); Assert.Contains("world loaded", text);
    }
}
