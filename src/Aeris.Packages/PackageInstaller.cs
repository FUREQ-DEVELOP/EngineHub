using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Aeris.Packages;

public sealed record PackageSpec(string Repository, string Tag, string Asset, string Component,
    string Version, string Folder)
{
    public static PackageSpec Bloom(string version) => new("RenderingLibrary", $"component-bloom-v{version}",
        $"atmera-bloom-{version}-win-x64.zip", "Bloom", version, "ATMERA/Bloom");
    public static PackageSpec ModuleFramework(string version) => new("RenderingLibrary",
        $"component-module-framework-v{version}", $"atmera-module-framework-{version}-win-x64.zip",
        "ModuleFramework", version, "ATMERA/ModuleFramework");
    public static PackageSpec EnginePlugin(string id, string version)
    {
        if (!Regex.IsMatch(id, "^[a-z][a-z0-9.-]{0,62}$")) throw new ArgumentException("Invalid plugin ID.");
        return new("GameEngine", $"plugin-{id}-v{version}", $"aeris-{id}-{version}-win-x64.zip",
            id, version, $"Aeris/{id}");
    }
}

public static class PackageInstaller
{
    private static readonly Regex Version = new("^[0-9]+\\.[0-9]+\\.[0-9]+$", RegexOptions.Compiled);

    public static async Task<string> InstallAsync(string projectRoot, PackageSpec package,
        CancellationToken cancellationToken = default)
    {
        if (!Version.IsMatch(package.Version)) throw new ArgumentException("Invalid package version.");
        if (!Regex.IsMatch(package.Folder, "^(ATMERA/(Bloom|ModuleFramework)|Aeris/[a-z][a-z0-9.-]{0,62})$") ||
            !Regex.IsMatch(package.Repository, "^[A-Za-z0-9.-]+$"))
            throw new ArgumentException("Invalid package destination or repository.");
        var root = Path.GetFullPath(projectRoot);
        Directory.CreateDirectory(root);
        var destination = Path.Combine(root, "Packages", package.Folder, package.Version);
        if (Directory.Exists(destination)) return destination;
        var staging = Path.Combine(root, ".aeris-download-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            await DownloadAsync(package, staging, cancellationToken);
            var archive = Path.Combine(staging, package.Asset);
            var expected = (await File.ReadAllTextAsync(archive + ".sha256", cancellationToken)).Trim();
            await using var input = File.OpenRead(archive);
            var actual = Convert.ToHexString(await SHA256.HashDataAsync(input, cancellationToken));
            if (!Regex.IsMatch(expected, "^[a-fA-F0-9]{64}$") ||
                !string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Package SHA-256 mismatch.");
            var expanded = Path.Combine(staging, "expanded");
            VerifyAndExtract(archive, expanded, package);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            Directory.Move(expanded, destination);
            return destination;
        }
        finally { Directory.Delete(staging, true); }
    }

    private static async Task DownloadAsync(PackageSpec package, string folder, CancellationToken token)
    {
        var process = new ProcessStartInfo("gh") { UseShellExecute = false, RedirectStandardError = true,
            RedirectStandardOutput = true, CreateNoWindow = true };
        foreach (var argument in new[] { "release", "download", package.Tag, "--repo",
            "FUREQ-DEVELOP/" + package.Repository, "--dir", folder, "--pattern", package.Asset + "*" })
            process.ArgumentList.Add(argument);
        using var running = Process.Start(process) ?? throw new InvalidOperationException("GitHub CLI is unavailable.");
        var stderr = running.StandardError.ReadToEndAsync(token);
        var stdout = running.StandardOutput.ReadToEndAsync(token);
        await running.WaitForExitAsync(token);
        await stdout;
        if (running.ExitCode != 0) throw new IOException("Package download failed: " + await stderr);
        if (!File.Exists(Path.Combine(folder, package.Asset)) ||
            !File.Exists(Path.Combine(folder, package.Asset + ".sha256")))
            throw new InvalidDataException("Release assets are incomplete.");
    }

    public static void VerifyAndExtract(string archive, string destination, PackageSpec package)
    {
        using var zip = ZipFile.OpenRead(archive);
        var files = zip.Entries.Where(x => x.Name.Length > 0).ToArray();
        if (files.Sum(x => x.Length) > 256L * 1024 * 1024) throw new InvalidDataException("Package is too large.");
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in files)
        {
            var name = entry.FullName;
            if (name.StartsWith('/') || name.Contains('\\') || name.Contains(':') ||
                name.Split('/').Any(x => x is ".." or "." or "") || !names.Add(name))
                throw new InvalidDataException("Unsafe or duplicate package path.");
        }
        var manifestEntry = zip.GetEntry("manifest.json");
        if (manifestEntry is null || manifestEntry.Length > 65536 || !names.Contains("LICENSE"))
            throw new InvalidDataException("Package manifest or license is missing.");
        using var manifest = JsonDocument.Parse(manifestEntry.Open());
        var root = manifest.RootElement;
        if (root.GetProperty("component").GetString() != package.Component ||
            root.GetProperty("version").GetString() != package.Version ||
            root.GetProperty("platform").GetString() != "win-x64")
            throw new InvalidDataException("Package identity mismatch.");
        var listed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in root.GetProperty("files").EnumerateArray())
        {
            var path = file.GetProperty("path").GetString()!;
            var entry = zip.GetEntry(path);
            if (entry is null || path == "manifest.json" || !listed.Add(path))
                throw new InvalidDataException("Invalid manifest entry.");
            using var stream = entry.Open();
            var digest = Convert.ToHexString(SHA256.HashData(stream));
            if (!digest.Equals(file.GetProperty("sha256").GetString(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Package file SHA-256 mismatch: " + path);
        }
        if (listed.Count != files.Length - 1) throw new InvalidDataException("Unlisted package file.");
        Directory.CreateDirectory(destination);
        foreach (var entry in files)
        {
            var path = Path.Combine(destination, entry.FullName.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            entry.ExtractToFile(path);
        }
    }
}
