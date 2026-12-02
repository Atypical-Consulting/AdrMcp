#:package Isotope@0.2.0
// AdrMcp's build: CI runs `dotnet run build.cs -- test` (windows, macos) or `-- coverage` (ubuntu), the
// release job `-- verify-pack mcpb --version X.Y.Z`. Needs the .NET 11 SDK; the projects stay on net10.0.
using System.Globalization;
using System.IO.Compression;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Isotope;

var options = new Params(args);
var config = options.Get("configuration", "Release");
var noVersion = options.Require("version", out var version); // checked by the targets that need it
const double Threshold = 80; // percent of lines, the merge gate
const string Report = "AdrMcp.Tests/TestResults/coverage.cobertura.xml";
const string ServerManifest = ".mcp/server.json"; // MCP Registry manifest, packed into the nupkg
const string BundleManifest = "mcpb/manifest.json";
const string Packages = "nupkg";

Target restore = new("restore", ct => Sh.Run("dotnet", ["restore"], ct));
Target compile = new("compile", ct => Sh.Run("dotnet", ["build", "--no-restore", "-c", config], ct), restore);
Target test = new("test", ct => Sh.Run("dotnet", ["test", "--no-build", "-c", config], ct), compile);
Target coverage = new("coverage", async ct =>
{
    if (File.Exists(Report)) File.Delete(Report); // a stale report must not pass the gate
    // coverlet.msbuild resolves CoverletOutput against the test project, hence Report's path. The gate
    // reads that exact file: another collector's GUID-named report measures a different scope.
    var run = await Sh.Run("dotnet", ["test", "--no-build", "-c", config,
        "-p:CollectCoverage=true",
        "-p:CoverletOutputFormat=cobertura",
        "-p:CoverletOutput=./TestResults/coverage.cobertura.xml",
        "-p:Include=[AdrMcp]*",
        "-p:Exclude=[AdrMcp.Tests]*",
        "-p:ExcludeByFile=**/Program.cs",
        "--logger", "trx;LogFileName=test-results.trx"], ct);
    return run is Ok ? Gate() : run;
}, compile);

// Release packaging. release-please bumps Directory.Build.props (the package version); stamp sets the
// two JSON manifests to the same version, which its generic updater cannot reach. Target takes only
// async work, so the synchronous checks go through Task.FromResult (Atypical-Consulting/Isotope#75).
Target stamp = new("stamp", ct => Task.FromResult(noVersion ?? Stamp(version)));
Target pack = new("pack", ct =>
{
    if (Directory.Exists(Packages)) Directory.Delete(Packages, true); // verify-pack reads the only package
    return Sh.Run("dotnet", ["pack", "AdrMcp/AdrMcp.csproj", "-c", config, "--no-build", "-o", Packages], ct);
}, compile, stamp);
Target verifyPack = new("verify-pack", ct => Task.FromResult(noVersion ?? VerifyPack(version)), pack);
// npx is npx.cmd on Windows, which Sh.Run does not start by its bare name (Atypical-Consulting/Isotope#43):
// this target runs on Linux and macOS only, like the release job (ubuntu).
Target mcpb = new("mcpb", ct => Sh.Run("npx", ["-y", "@anthropic-ai/mcpb", "pack", "mcpb", "AdrMcp.mcpb"], ct), stamp);

return await Build.Run(args, restore, compile, test, coverage, stamp, pack, verifyPack, mcpb);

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

static Step Stamp(string version)
{
    Rewrite(ServerManifest, json =>
    {
        json["version"] = version;
        json["packages"]![0]!["version"] = version;
    });
    Rewrite(BundleManifest, json => json["version"] = version);
    return new Ok();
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

static Step VerifyPack(string want)
{
    var packages = Directory.GetFiles(Packages, "*.nupkg");
    if (packages.Length != 1)
        return new CheckFailed($"Expected one package in {Packages}/, found {packages.Length}");
    using var zip = ZipFile.OpenRead(packages[0]);
    if (zip.GetEntry(ServerManifest) is not { } entry)
        return new CheckFailed($"{ServerManifest} missing from {packages[0]}");
    using var stream = entry.Open();
    var got = JsonNode.Parse(stream)?["version"]?.GetValue<string>();
    if (got != want)
        return new CheckFailed($"Packaged manifest version {got} != {want} in {packages[0]}");
    Console.WriteLine($"Manifest OK: {want}");
    return new Ok();
}
