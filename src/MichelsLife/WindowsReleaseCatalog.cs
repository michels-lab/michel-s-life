using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MichelsLife;

// Stable desktop discovery is independent of GitHub's repository-wide "latest".
internal static class WindowsReleaseCatalog
{
    internal sealed record Candidate(Version Version, string DownloadUrl,
        string ChecksumUrl, string Notes, string ReleasePage);

    private static readonly Regex Tag = new(@"^v([0-9]+\.[0-9]+\.[0-9]+)(?:-android-v[0-9]+\.[0-9]+\.[0-9]+)?$",
        RegexOptions.CultureInvariant);
    private static string StringField(JsonElement obj, string name) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var v)
        && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    private static bool Flag(JsonElement obj, string name) =>
        !obj.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.False;

    internal static Candidate? Select(IEnumerable<JsonElement> releases, string repo, bool installed = false)
    {
        if (!Regex.IsMatch(repo, @"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$"))
            throw new ArgumentException("Invalid release repository");
        var candidates = new List<Candidate>();
        foreach (var release in releases)
        {
            if (release.ValueKind != JsonValueKind.Object || Flag(release,"draft") || Flag(release,"prerelease")) continue;
            var tag = StringField(release,"tag_name");
            var match = Tag.Match(tag);
            if (!match.Success || !Version.TryParse(match.Groups[1].Value, out var version) ||
                version.ToString(3) != match.Groups[1].Value || tag != tag.Trim()) continue;
            if (!release.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) continue;
            var prefix = $"https://github.com/{repo}/releases/download/{tag}/";
            string? Asset(string name)
            {
                var found = assets.EnumerateArray().Where(a => StringField(a,"name") == name).ToArray();
                if (found.Length != 1) return null;
                var url = StringField(found[0],"browser_download_url");
                return url == prefix + name ? url : null;
            }
            // Prefer the official canonical binary; legacy aliases must match their own checksum.
            var filename = installed ? $"MichelsLife-Setup-v{version.ToString(3)}.exe" : $"MichelsLife-Portable-v{version.ToString(3)}.exe";
            var exe = Asset(filename);
            var checksum = Asset(filename + ".sha256");
            if (!installed && (exe is null || checksum is null))
            {
                filename = $"MichelsLife-v{version.ToString(3)}.exe";
                exe = Asset(filename); checksum = Asset(filename + ".sha256");
            }
            if (exe is null || checksum is null) continue;
            candidates.Add(new Candidate(version, exe, checksum, StringField(release,"body"),
                $"https://github.com/{repo}/releases/tag/{tag}"));
        }
        if (candidates.Count == 0) return null;
        var newest = candidates.Max(c => c.Version)!;
        var best = candidates.Where(c => c.Version == newest).Distinct().ToArray();
        if (best.Length != 1) throw new InvalidDataException("Ambiguous stable Windows release");
        return best[0];
    }

    internal static bool IsInstalledCopy(string executable)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(executable))!;
        if (File.Exists(Path.Combine(folder,"unins000.exe")) || File.Exists(Path.Combine(folder,"unins001.exe"))) return true;
        foreach(var special in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
        {
            var root = Environment.GetFolderPath(special);
            if (!string.IsNullOrWhiteSpace(root) && (folder+Path.DirectorySeparatorChar).StartsWith(
                Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,
                StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    internal static bool IsPortableName(string path) => Regex.IsMatch(Path.GetFileName(path),
        @"^MichelsLife(?:-Portable)?-v[0-9]+\.[0-9]+\.[0-9]+\.exe$|^MichelsLife_v[0-9]+\.[0-9]+\.[0-9]+_downloaded\.exe$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    internal static string ParseChecksum(string text, string downloadUrl)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 1024)
            throw new InvalidDataException("Invalid update checksum");
        var fields = text.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length < 1 || fields.Length > 2 || fields[0].Length != 64 || !fields[0].All(Uri.IsHexDigit))
            throw new InvalidDataException("Invalid update checksum");
        var filename = new Uri(downloadUrl).Segments.Last();
        if (fields.Length == 2 && fields[1].TrimStart('*') != filename)
            throw new InvalidDataException("Update checksum filename mismatch");
        return fields[0].ToLowerInvariant();
    }

    // Asset downloads are public and never receive credentials. Inspect every
    // redirect before following it; the default HttpClient redirect behavior
    // would otherwise hide the actual checksum/package origin.
    private static readonly HttpClient AssetHttp = new(new HttpClientHandler { AllowAutoRedirect=false })
        { Timeout=TimeSpan.FromSeconds(45) };
    internal const long MaxPackageBytes=1024L*1024*1024;
    private static bool AssetOrigin(Uri uri) => uri.IsAbsoluteUri && uri.Scheme=="https" &&
        uri.IsDefaultPort && string.IsNullOrEmpty(uri.UserInfo) &&
        (uri.Host.Equals("github.com",StringComparison.OrdinalIgnoreCase) ||
         uri.Host.Equals("release-assets.githubusercontent.com",StringComparison.OrdinalIgnoreCase) ||
         uri.Host.Equals("objects.githubusercontent.com",StringComparison.OrdinalIgnoreCase) ||
         uri.Host.Equals("github-releases.githubusercontent.com",StringComparison.OrdinalIgnoreCase));

    private static async Task<HttpResponseMessage> OpenAssetAsync(HttpClient client,string url,CancellationToken token)
    {
        Uri current=new(url,UriKind.Absolute);
        for(int redirect=0;redirect<=5;redirect++)
        {
            if(!AssetOrigin(current))throw new InvalidDataException("Update asset origin rejected.");
            using var request=new HttpRequestMessage(HttpMethod.Get,current);
            request.Headers.UserAgent.ParseAdd("MichelsLife/Windows");
            var response=await client.SendAsync(request,HttpCompletionOption.ResponseHeadersRead,token);
            if((int)response.StatusCode is 301 or 302 or 303 or 307 or 308)
            {
                using(response)
                {
                    if(response.Headers.Location is not Uri location)throw new InvalidDataException("Update redirect missing location.");
                    current=new Uri(current,location);
                }
                continue;
            }
            try
            {
                response.EnsureSuccessStatusCode();
                if(response.RequestMessage?.RequestUri is not Uri final || !AssetOrigin(final))
                    throw new InvalidDataException("Update response origin rejected.");
                return response;
            }
            catch{response.Dispose();throw;}
        }
        throw new InvalidDataException("Update redirect limit exceeded.");
    }

    internal static async Task<string> ReadChecksumAsync(Candidate candidate,HttpClient? client=null)
    {
        using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(45));
        using var response=await OpenAssetAsync(client??AssetHttp,candidate.ChecksumUrl,deadline.Token);
        if(response.Content.Headers.ContentLength is long length && (length<1||length>1024))
            throw new InvalidDataException("Invalid update checksum size.");
        await using var input=await response.Content.ReadAsStreamAsync(deadline.Token);
        using var data=new MemoryStream();
        byte[] buffer=new byte[256];int read;
        while((read=await input.ReadAsync(buffer.AsMemory(),deadline.Token))>0)
        {
            if(data.Length+read>1024)throw new InvalidDataException("Update checksum too large.");
            data.Write(buffer,0,read);
        }
        return ParseChecksum(System.Text.Encoding.UTF8.GetString(data.ToArray()).TrimStart('\uFEFF'),candidate.DownloadUrl);
    }

    internal static async Task DownloadVerifiedAsync(Candidate candidate,string destination,string expectedHash,HttpClient? client=null)
    {
        using var deadline=new CancellationTokenSource(TimeSpan.FromMinutes(10));
        using var response=await OpenAssetAsync(client??AssetHttp,candidate.DownloadUrl,deadline.Token);
        if(response.Content.Headers.ContentLength is long length && (length<1||length>MaxPackageBytes))
            throw new InvalidDataException("Update package size rejected.");
        await using var input=await response.Content.ReadAsStreamAsync(deadline.Token);
        await WindowsUpdateTransaction.StageAsync(input,destination,expectedHash,MaxPackageBytes,deadline.Token,response.Content.Headers.ContentLength);
    }

    internal static async Task<Candidate?> DiscoverAsync(HttpClient client, string repo, bool installed = false)
    {
        if (!Regex.IsMatch(repo, @"^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$"))
            throw new ArgumentException("Invalid release repository");
        var releases = new List<JsonElement>();
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(45));
        for (int page = 1; page <= 10; page++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get,
                $"https://api.github.com/repos/{repo}/releases?per_page=100&page={page}");
            request.Headers.UserAgent.ParseAdd("MichelsLife/Windows");
            request.Headers.Accept.ParseAdd("application/vnd.github+json");
            using var response = await client.SendAsync(request, deadline.Token);
            response.EnsureSuccessStatusCode();
            using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(deadline.Token));
            if (document.RootElement.ValueKind != JsonValueKind.Array)
                throw new InvalidDataException("Invalid release catalog");
            releases.AddRange(document.RootElement.EnumerateArray().Select(r => r.Clone()));
            if (document.RootElement.GetArrayLength() < 100) return Select(releases, repo, installed);
        }
        throw new InvalidDataException("Release history exceeds bounded scan");
    }
}
