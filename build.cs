#:package Isotope@0.1.0
// AdrMcp's build: CI runs `dotnet run build.cs -- test` (windows, macos) or `-- coverage` (ubuntu).
// Needs the .NET 11 SDK; the projects themselves stay on net10.0.
using System.Globalization;
using System.Xml.Linq;
using Isotope;

var config = new Params(args).Get("configuration", "Release");
const double Threshold = 80; // percent of lines, the merge gate
const string Report = "AdrMcp.Tests/TestResults/coverage.cobertura.xml";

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

return await Build.Run(args, restore, compile, test, coverage);

// The gate is not a tool, but Step has no case for a failed check: ToolFailed carries the reason
// for now (Atypical-Consulting/Isotope#70).
static Step Gate()
{
    if (!File.Exists(Report))
        return new ToolFailed("coverage", 1, $"No coverage report found at {Report}");
    var lineRate = XDocument.Load(Report).Root?.Attribute("line-rate")?.Value;
    if (!double.TryParse(lineRate, CultureInfo.InvariantCulture, out var rate))
        return new ToolFailed("coverage", 1, $"No line-rate in {Report}");
    var percent = rate * 100;
    Console.WriteLine($"Coverage: {percent:F2}% (threshold {Threshold}%)");
    return percent >= Threshold
        ? new Ok()
        : new ToolFailed("coverage", 1, $"Coverage {percent:F2}% is below the {Threshold}% threshold");
}
