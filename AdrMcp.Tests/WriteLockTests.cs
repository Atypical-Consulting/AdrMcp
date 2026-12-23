namespace AdrMcp.Tests;

public class WriteLockTests
{
    [Fact]
    public void Parallel_creates_get_distinct_ids_and_files()
    {
        using var env = new TestEnv();
        const int n = 16;

        var results = Enumerable.Range(0, n).AsParallel().WithDegreeOfParallelism(n)
            .Select(i => env.Authoring.CreateAdr($"Decision {i}", previewOnly: false))
            .ToList();

        Assert.Equal(n, results.Count);
        Assert.Equal(n, Directory.GetFiles(env.Root, "*.md").Length);
        Assert.Equal(n, env.Repo.LoadAll().Select(a => a.Id).Distinct().Count());
    }
}
