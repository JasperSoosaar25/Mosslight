using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Mosslight.Core;

public record Project([property: JsonPropertyName("project_id")] string Id, string Title, string Author,
    string Description, int Downloads, string Slug);
public record BuildFile(string Name, string Url, string Sha512, string Version, string[] Dependencies);
public record GameBuild(string Version, string Type, bool Recommended);

public class Catalog(HttpClient http)
{
    const string Api = "https://api.modrinth.com/v2";
    public static HttpClient NewClient()
    {
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, AutomaticDecompression = DecompressionMethods.All })
        { Timeout = TimeSpan.FromSeconds(45) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mosslight/0.1.0 (+https://github.com/JasperSoosaar25/Mosslight)");
        return client;
    }
    static string Encode(string s) => Uri.EscapeDataString(s);
    static string Json(object o) => Encode(JsonSerializer.Serialize(o));

    public async Task<GameBuild[]> Versions(string loader, string? game, CancellationToken cancel)
    {
        var uid = loader == "Intermediary" ? "net.fabricmc.intermediary" : Library.Loaders[loader];
        string url = "https://meta.prismlauncher.org/v1/" + uid + "/index.json";
        var data = await http.GetStringAsync(url, cancel);
        using var doc = JsonDocument.Parse(data);
        return doc.RootElement.GetProperty("versions").EnumerateArray().Where(v =>
            game == null || !v.TryGetProperty("requires", out var deps) || deps.EnumerateArray().All(dep =>
                dep.GetProperty("uid").GetString() != "net.minecraft" ||
                !dep.TryGetProperty("equals", out var eq) || eq.GetString() == game))
            .Select(v => new GameBuild(v.GetProperty("version").GetString()!,
                v.TryGetProperty("type", out var type) ? type.GetString() ?? "" : "",
                v.TryGetProperty("recommended", out var rec) && rec.GetBoolean())).ToArray();
    }
    public async Task<Project[]> Search(string q, string kind, Instance? i, int offset, CancellationToken cancel)
    {
        var facets = new List<string[]> { new[] { "project_type:" + kind } };
        if (i != null && kind != "modpack")
        {
            facets.Add(["versions:" + i.Version]);
            if (kind == "mod" && i.Loader != "Vanilla") facets.Add(["categories:" + i.Loader.ToLowerInvariant()]);
        }
        var url = $"{Api}/search?query={Encode(q)}&limit=12&offset={offset}&index=downloads&facets={Json(facets)}";
        using var doc = JsonDocument.Parse(await http.GetStringAsync(url, cancel));
        return doc.RootElement.GetProperty("hits").Deserialize<Project[]>(new JsonSerializerOptions(JsonSerializerDefaults.Web)) ?? [];
    }
    public async Task<BuildFile> Latest(string id, string kind, Instance? i, CancellationToken cancel)
    {
        string url = $"{Api}/project/{Encode(id)}/version";
        if (i != null && kind != "modpack")
        {
            url += "?game_versions=" + Json(new[] { i.Version });
            if (kind == "mod")
            {
                if (i.Loader == "Vanilla") throw new InvalidOperationException("Choose a modded instance first.");
                url += "&loaders=" + Json(new[] { i.Loader.ToLowerInvariant() });
            }
        }
        using var doc = JsonDocument.Parse(await http.GetStringAsync(url, cancel));
        var versions = doc.RootElement.EnumerateArray().Where(v => v.GetProperty("version_type").GetString() == "release").ToArray();
        if (versions.Length == 0) throw new InvalidOperationException("No matching stable release. Check the project's versions on Modrinth.");
        var v = versions.OrderByDescending(x => x.GetProperty("date_published").GetDateTimeOffset()).First();
        var files = v.GetProperty("files").EnumerateArray().OrderByDescending(f => f.GetProperty("primary").GetBoolean());
        var file = files.First();
        var names = v.GetProperty("dependencies").EnumerateArray()
            .Where(d => d.GetProperty("dependency_type").GetString() == "required")
            .Select(d => d.GetProperty("project_id").GetString() ?? "Check project page").Distinct().ToArray();
        return new(file.GetProperty("filename").GetString()!, file.GetProperty("url").GetString()!,
            file.GetProperty("hashes").GetProperty("sha512").GetString()!,
            v.GetProperty("version_number").GetString()!, names);
    }
    public async Task<string> Download(BuildFile file, string folder, string extension, CancellationToken cancel)
    {
        if (!Files.SafeName(file.Name) || !file.Name.EndsWith(extension, StringComparison.OrdinalIgnoreCase) ||
            !Uri.TryCreate(file.Url, UriKind.Absolute, out var url) || url.Scheme != "https" ||
            url.Host != "cdn.modrinth.com" || !url.IsDefaultPort || url.UserInfo.Length != 0 || file.Sha512.Length != 128)
            throw new InvalidDataException("Unexpected file name, source or checksum.");
        Directory.CreateDirectory(folder);
        Files.CheckLink(folder);
        string final = Path.Combine(folder, file.Name);
        if (File.Exists(final) || File.Exists(final + ".disabled")) throw new IOException("That file already exists. Check the instance folder.");
        string tmp = Path.Combine(folder, ".mosslight-" + Guid.NewGuid() + ".part");
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            timeout.CancelAfter(TimeSpan.FromMinutes(5));
            using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await using var input = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA512);
            await using (var output = new FileStream(tmp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
            {
                byte[] buffer = new byte[81920];
                int n;
                while ((n = await input.ReadAsync(buffer, timeout.Token)) != 0)
                {
                    if (output.Length + n > 1024L * 1024 * 1024) throw new InvalidDataException("Download exceeds 1 GB.");
                    hash.AppendData(buffer, 0, n);
                    await output.WriteAsync(buffer.AsMemory(0, n), timeout.Token);
                }
            }
            if (!Convert.ToHexString(hash.GetHashAndReset()).Equals(file.Sha512, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("SHA-512 mismatch. The download was discarded.");
            File.Move(tmp, final);
            return final;
        }
        finally { File.Delete(tmp); }
    }
}
