using System.Net;
using System.Security.Cryptography;
using Mosslight.Core;
using Xunit;

namespace Mosslight.Tests;

public sealed class CatalogTests : IDisposable
{
    sealed class Stub(byte[] file) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(file) });
    }
    readonly string temp = Directory.CreateTempSubdirectory("Catalog-").FullName;
    readonly byte[] payload = [3, 1, 4, 1, 5];
    BuildFile Example => new("test.jar", "https://cdn.modrinth.com/test.jar", Convert.ToHexString(SHA512.HashData(payload)), "1.0", []);
    public void Dispose() => Directory.Delete(temp, true);
    [Fact]
    public void IdentifiableUserAgent()
    {
        using var c = Catalog.NewClient();
        Assert.Contains("Mosslight/", c.DefaultRequestHeaders.UserAgent.ToString());
    }
    [Theory]
    [InlineData("../bad.jar", "https://cdn.modrinth.com/test.jar")]
    [InlineData("test.exe", "https://cdn.modrinth.com/test.jar")]
    [InlineData("test.jar", "https://cdn.modrinth.com.example.org/test.jar")]
    [InlineData("test.jar", "http://cdn.modrinth.com/test.jar")]
    [InlineData("test.jar", "https://cdn.modrinth.com:8443/test.jar")]
    public async Task RejectsUnsafeFiles(string name, string url)
    {
        using var c = new HttpClient(new Stub(payload));
        await Assert.ThrowsAsync<InvalidDataException>(() => new Catalog(c).Download(Example with { Name = name, Url = url }, temp, ".jar", default));
        Assert.Empty(Directory.GetFiles(temp));
    }
    [Fact]
    public async Task CorruptDownloadIsRemoved()
    {
        using var c = new HttpClient(new Stub([1, 2]));
        await Assert.ThrowsAsync<InvalidDataException>(() => new Catalog(c).Download(Example, temp, ".jar", default));
        Assert.Empty(Directory.GetFiles(temp));
    }
    [Fact]
    public async Task GoodDownloadNeverOverwrites()
    {
        using var c = new HttpClient(new Stub(payload));
        var catalog = new Catalog(c);
        string file = await catalog.Download(Example, temp, ".jar", default);
        Assert.Equal(payload, File.ReadAllBytes(file));
        await Assert.ThrowsAsync<IOException>(() => catalog.Download(Example, temp, ".jar", default));
    }
    [Fact]
    public async Task CancellationCleansUp()
    {
        using var c = new HttpClient(new Stub(payload));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new Catalog(c).Download(Example, temp, ".jar", new CancellationToken(true)));
        Assert.Empty(Directory.GetFiles(temp));
    }
}
