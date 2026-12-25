using DotNet.Testcontainers.Builders;

[assembly: CollectionBehavior(DisableTestParallelization = true)] // one database, small computers

namespace OrganicOption.IntegrationTests.Infrastructure;

/// <summary>These tests need Docker. Where it does not run they are skipped and say so; they never fail for that reason.</summary>
public static class DockerProbe
{
    /// <summary>Why the tests cannot run here; null = Docker answers.</summary>
    public static string? Missing { get; } = Find();

    private static string? Find()
    {
        try
        {
            _ = new ContainerBuilder(ApiFixture.DatabaseImage).Build(); // looks for the Docker engine and asks it for a ping
            return null;
        }
        catch (Exception ex)
        {
            return $"Docker is not reachable, start Docker Desktop to run the integration tests ({ex.GetType().Name}).";
        }
    }
}

public sealed class DockerFactAttribute : FactAttribute
{
    public DockerFactAttribute() => Skip = DockerProbe.Missing;
}

public sealed class DockerTheoryAttribute : TheoryAttribute
{
    public DockerTheoryAttribute() => Skip = DockerProbe.Missing;
}
