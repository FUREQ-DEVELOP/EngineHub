using Aeris.Packages;

var project = Path.Combine(Path.GetTempPath(), "Aeris.Package.Tests", Guid.NewGuid().ToString("N"));
try
{
    var installed = await PackageInstaller.InstallAsync(project, PackageSpec.Bloom("0.1.0"));
    if (!File.Exists(Path.Combine(installed, "lib", "ATMERA.Bloom.lib")) ||
        !File.Exists(Path.Combine(installed, "LICENSE")))
        throw new Exception("Bloom package is incomplete.");
    if (await PackageInstaller.InstallAsync(project, PackageSpec.Bloom("0.1.0")) != installed)
        throw new Exception("Package install is not idempotent.");
    Console.WriteLine("Aeris project-local Bloom package test passed.");
}
finally { if (Directory.Exists(project)) Directory.Delete(project, true); }
