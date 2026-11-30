using System.Xml.Linq;

namespace SanApp.Application.Tests.Architecture;

public sealed class DependencyTests
{
    [Fact]
    public void DomainHasNoProjectDependencies()
    {
        var references = GetProjectReferences(@"SanApp.Domain\SanApp.Domain.csproj");

        Assert.Empty(references);
    }

    [Fact]
    public void ApplicationDependsOnlyOnDomain()
    {
        var references = GetProjectReferences(@"SanApp.Application\SanApp.Application.csproj");

        Assert.Equal(["SanApp.Domain"], references);
    }

    [Fact]
    public void InfrastructureDependsOnlyOnApplicationAndDomain()
    {
        var references = GetProjectReferences(@"SanApp.Infrastructure\SanApp.Infrastructure.csproj");

        Assert.Equal(["SanApp.Application", "SanApp.Domain"], references);
    }

    [Fact]
    public void ClientHasNoInfrastructureOrDatabaseDependencies()
    {
        var projectPath = Path.Combine(FindRepositoryRoot(), "SanApp", "SanApp.Client", "SanApp.Client.csproj");
        var project = XDocument.Load(projectPath);
        var projectReferences = project.Descendants()
            .Where(element => element.Name.LocalName == "ProjectReference")
            .Select(element => element.Attribute("Include")?.Value)
            .Where(value => value is not null)
            .ToArray();
        var databasePackages = project.Descendants()
            .Where(element => element.Name.LocalName == "PackageReference")
            .Select(element => element.Attribute("Include")?.Value)
            .Where(value => value is not null)
            .Where(value => value!.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
                || value.StartsWith("Npgsql", StringComparison.Ordinal))
            .ToArray();

        Assert.Empty(projectReferences);
        Assert.Empty(databasePackages);
    }

    private static string[] GetProjectReferences(string relativePath)
    {
        var projectPath = Path.Combine(FindRepositoryRoot(), relativePath);
        var projectDirectory = Path.GetDirectoryName(projectPath)!;
        var project = XDocument.Load(projectPath);

        return project.Descendants()
            .Where(element => element.Name.LocalName == "ProjectReference")
            .Select(element => element.Attribute("Include")?.Value)
            .Where(value => value is not null)
            .Select(value => Path.GetFileNameWithoutExtension(Path.GetFullPath(Path.Combine(projectDirectory, value!))))
            .Order(StringComparer.Ordinal)
            .ToArray();
    }

    private static string FindRepositoryRoot()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Environment.CurrentDirectory })
        {
            for (var directory = new DirectoryInfo(start); directory is not null; directory = directory.Parent)
            {
                if (File.Exists(Path.Combine(directory.FullName, "SanApp.slnx")))
                {
                    return directory.FullName;
                }
            }
        }

        throw new DirectoryNotFoundException("Could not locate the SanApp solution root.");
    }
}
