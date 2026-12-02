#:package Isotope@0.3.0
#:package Isotope.DotNet@0.3.0
// AdrMcp's build: CI runs `dotnet run build.cs -- test` (windows, macos) or `-- coverage` (ubuntu), the
// release job `-- verify-pack mcpb --version X.Y.Z`. Needs the .NET 11 SDK; the projects stay on net10.0.
using System.Globalization;
using System.IO.Compression;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Isotope;

return await new AdrMcpBuild(args).Run();

partial class AdrMcpBuild(string[] args) : IsotopeBuild(args)
{
    const double Threshold = 80; // percent of lines, the merge gate
    const string Report = "AdrMcp.Tests/TestResults/coverage.cobertura.xml";
    const string ServerManifest = ".mcp/server.json"; // MCP Registry manifest, packed into the nupkg
    const string BundleManifest = "mcpb/manifest.json";
    const string Packages = "nupkg";

    string Configuration => Option("Release"); // --configuration

    [Target]
    Cmd Restore() => DotNet.Restore();

    [Target, After(nameof(Restore))]
    Cmd Compile() => DotNet.Build(configuration: Configuration, noRestore: true);

    [Target, After(nameof(Compile))]
    Cmd Test() => DotNet.Test(configuration: Configuration, noBuild: true);

    [Target, After(nameof(Compile))]
    async Task<Step> Coverage(CancellationToken ct)
    {
        if (File.Exists(Report)) File.Delete(Report); // a stale report must not pass the gate
        // coverlet.msbuild resolves CoverletOutput against the test project, hence Report's path. The gate
        // reads that exact file: another collector's GUID-named report measures a different scope.
        var run = await Sh.Run(DotNet.Test(configuration: Configuration, noBuild: true, extra:
        [
            "-p:CollectCoverage=true",
            "-p:CoverletOutputFormat=cobertura",
            "-p:CoverletOutput=./TestResults/coverage.cobertura.xml",
            "-p:Include=[AdrMcp]*",
            "-p:Exclude=[AdrMcp.Tests]*",
            "-p:ExcludeByFile=**/Program.cs",
            "--logger", "trx;LogFileName=test-results.trx",
        ]), ct);
        return run is Ok ? Gate() : run;
    }

    // Release packaging. release-please bumps Directory.Build.props (the package version); stamp sets the
    // two JSON manifests to the same version, which its generic updater cannot reach.
    [Target]
    Step Stamp()
    {
        if (Require("version", out var version) is { } missing) return missing;
        Rewrite(ServerManifest, json =>
        {
            json["version"] = version;
            json["packages"]![0]!["version"] = version;
        });
        Rewrite(BundleManifest, json => json["version"] = version);
        return new Ok();
    }

    [Target, After(nameof(Compile), nameof(Stamp))]
    Cmd Pack()
    {
        if (Directory.Exists(Packages)) Directory.Delete(Packages, true); // verify-pack reads the only package
        return DotNet.Pack("AdrMcp/AdrMcp.csproj", Configuration, noBuild: true, output: Packages);
    }

    [Target, After(nameof(Pack))]
    Step VerifyPack()
    {
        if (Require("version", out var version) is { } missing) return missing;
        var packages = Directory.GetFiles(Packages, "*.nupkg");
        if (packages.Length != 1)
            return new CheckFailed($"Expected one package in {Packages}/, found {packages.Length}");
        using var zip = ZipFile.OpenRead(packages[0]);
        if (zip.GetEntry(ServerManifest) is not { } entry)
            return new CheckFailed($"{ServerManifest} missing from {packages[0]}");
        using var stream = entry.Open();
        var got = JsonNode.Parse(stream)?["version"]?.GetValue<string>();
        if (got != version)
            return new CheckFailed($"Packaged manifest version {got} != {version} in {packages[0]}");
        Console.WriteLine($"Manifest OK: {version}");
        return new Ok();
    }

    [Target, After(nameof(Stamp))]
    Cmd Mcpb() => new("npx", "-y", "@anthropic-ai/mcpb", "pack", "mcpb", "AdrMcp.mcpb");

    static Step Gate()
    {
        if (!File.Exists(Report))
            return new CheckFailed($"No coverage report found at {Report}");
        var lineRate = XDocument.Load(Report).Root?.Attribute("line-rate")?.Value;
        if (!double.TryParse(lineRate, CultureInfo.InvariantCulture, out var rate))
            return new CheckFailed($"No line-rate in {Report}");
        var percent = rate * 100;
        Console.WriteLine($"Coverage: {percent:F2}% (threshold {Threshold}%)");
        return percent >= Threshold
            ? new Ok()
            : new CheckFailed($"Coverage {percent:F2}% is below the {Threshold}% threshold");
    }

    // Writes the file as `jq` did before (two-space indent, characters unescaped, final newline): the
    // current manifests come out byte for byte as jq wrote them. Characters outside the BMP (emoji)
    // would be escaped, where jq writes them raw.
    static void Rewrite(string path, Action<JsonNode> edit)
    {
        var json = JsonNode.Parse(File.ReadAllText(path))!;
        edit(json);
        using var file = File.Create(path);
        using (var writer = new Utf8JsonWriter(file, new JsonWriterOptions
               { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, NewLine = "\n" }))
            json.WriteTo(writer);
        file.WriteByte((byte)'\n');
    }
}
