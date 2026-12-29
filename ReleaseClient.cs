#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace DesktopUpdates;

// Only explicit UI actions call this client. GitHub returns drafts to maintainers,
// and /latest omits previews, so select the newest eligible published tag ourselves.
internal static class ReleaseClient
{
    [DataContract]
    internal sealed class Release
    {
        [DataMember] public string tag_name = "";
        [DataMember(IsRequired = true)] public bool draft = true;
        [DataMember(IsRequired = true)] public bool prerelease = true;
        [DataMember] public Asset[] assets = Array.Empty<Asset>();
    }

    [DataContract]
    internal sealed class Asset
    {
        [DataMember] public string name = "";
        [DataMember] public string digest = "";
        [DataMember] public long id = 0;
        [DataMember] public int size = 0;
    }

    internal const int Limit = 16 * 1024 * 1024;
    private static readonly HttpClient Web = new HttpClient
    {
        // Do not accept an API host from settings or release metadata.
        BaseAddress = new Uri("https://api.github.com/"),
        Timeout = TimeSpan.FromSeconds(60),
        MaxResponseContentBufferSize = Limit
    };

    internal static async Task<byte[]> PublicFile(string endpoint, bool binary)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
        request.Headers.UserAgent.ParseAdd("DesktopUpdates/1.0");
        request.Headers.Accept.ParseAdd(binary ? "application/octet-stream" : "application/vnd.github+json");
        using var response = await Web.SendAsync(request).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
    }

    private static bool Valid(byte[] bytes, Asset asset)
    {
        if (bytes.Length != asset.size) return false;
        using var hash = SHA256.Create();
        var digest = "sha256:" + BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", "");
        return string.Equals(digest, asset.digest, StringComparison.OrdinalIgnoreCase);
    }

    // Repository and filenames are application constants. Never use a remote
    // asset name, directory or download URL as a filesystem path or command.
    internal static async Task<string?> Download(string repository, string current, string folder,
        Func<string, bool, Task<byte[]>> fetch, params string[] files)
    {
        var installed = ReleaseVersion.Parse(current) ?? throw new InvalidDataException("Unknown installed version.");
        string root = "repos/DewiMorgan-org/" + repository + "/releases";
        var json = await fetch(root + "?per_page=100", false).ConfigureAwait(false);
        using var stream = new MemoryStream(json, false);
        var releases = (Release[]?)new DataContractJsonSerializer(typeof(Release[])).ReadObject(stream);
        if (releases == null) throw new InvalidDataException("Invalid releases response.");
        Version best = installed;
        Release? update = null;
        foreach (var release in releases)
        {
            if (release.draft || release.tag_name == null || !release.tag_name.StartsWith('v')) continue;
            var version = ReleaseVersion.Parse(release.tag_name.Substring(1));
            if (version == null || version <= best) continue;
            if ((release.prerelease || version.Revision != int.MaxValue) && installed.Revision == int.MaxValue) continue;
            update = release;
            best = version;
        }
        if (update == null) return null;
        if (update.assets == null) throw new InvalidDataException("Missing release assets.");
        var file = files.FirstOrDefault(f => update.assets.Any(a => a.name == f));
        if (file == null) throw new InvalidDataException("No Windows download for " + update.tag_name);
        var asset = update.assets.Single(a => a.name == file);
        if (asset.size <= 0 || asset.size > Limit || asset.id <= 0 || string.IsNullOrEmpty(asset.digest))
            throw new InvalidDataException("Missing or invalid GitHub asset metadata.");
        string directory = Path.Combine(folder, repository, update.tag_name);
        string path = Path.Combine(directory, file);
        if (File.Exists(path) && new FileInfo(path).Length == asset.size &&
            Valid(await File.ReadAllBytesAsync(path).ConfigureAwait(false), asset))
            return path;
        byte[] data = await fetch(root + "/assets/" + asset.id.ToString(System.Globalization.CultureInfo.InvariantCulture), true)
            .ConfigureAwait(false);
        if (!Valid(data, asset)) throw new InvalidDataException("Download failed SHA-256 verification.");
        Directory.CreateDirectory(directory);
        string temp = Path.Combine(directory, Guid.NewGuid().ToString("N") + ".part");
        try
        {
            await File.WriteAllBytesAsync(temp, data).ConfigureAwait(false);
            if (File.Exists(path)) File.Replace(temp, path, null);
            else File.Move(temp, path);
            return path;
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
