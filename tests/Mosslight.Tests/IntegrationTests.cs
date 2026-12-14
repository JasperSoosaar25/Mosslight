using Mosslight.Core;
using Xunit;

namespace Mosslight.Tests;

[Trait("Category", "Integration")]
public class IntegrationTests
{
    [Fact]
    public async Task LivePrismMetadata()
    {
        using var http = Catalog.NewClient();
        var catalog = new Catalog(http);
        foreach (var name in Library.Loaders.Keys.Append("Intermediary"))
        {
            var versions = await catalog.Versions(name, null, default);
            Assert.NotEmpty(versions);
        }
        var forge = await catalog.Versions("Forge", "1.20.1", default);
        Assert.NotEmpty(forge);
        Assert.All(forge, v => Assert.False(string.IsNullOrEmpty(v.Version)));
    }
    [Fact]
    public async Task LiveModrinth()
    {
        using var http = Catalog.NewClient();
        var catalog = new Catalog(http);
        Instance i = new("Example", "Example", "1.21.4", "Fabric", "0.16.10", 0, 0, "");
        foreach (var kind in new[] { "mod", "modpack", "resourcepack", "shader" })
        {
            var results = await catalog.Search(kind == "mod" ? "sodium" : "", kind, i, 0, default);
            Assert.NotEmpty(results);
            var project = results.First();
            Assert.NotEmpty(project.Title);
            Assert.NotEmpty(project.Id);
            var file = await catalog.Latest(project.Id, kind, i, default);
            Assert.Equal(128, file.Sha512.Length);
            Assert.StartsWith("https://cdn.modrinth.com/", file.Url);
            Assert.True(Files.SafeName(file.Name));
        }
    }
    [Fact]
    public void ReadLocalPrismWithoutLaunching()
    {
        var lib = Library.Locate(new());
        if (!File.Exists(lib.Executable)) return;
        List<string> errors = [];
        var items = lib.Scan(errors);
        Assert.Empty(errors);
        foreach (var i in items)
        {
            Assert.Contains(i.Id, lib.Command(i).ArgumentList);
            Assert.NotEmpty(i.Version);
            _ = Files.Worlds(i);
        }
    }
}
