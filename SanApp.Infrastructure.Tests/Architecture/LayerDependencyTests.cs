using System.Reflection;
using SanApp.Domain.Users;
using SanApp.Infrastructure.Persistence;
using Xunit;

namespace SanApp.Infrastructure.Tests.Architecture;

public sealed class LayerDependencyTests
{
    [Fact]
    public void Domain_has_no_references_to_outer_application_layers()
    {
        var referencedAssemblies = GetReferencedAssemblyNames(typeof(ProgramUser).Assembly);

        Assert.DoesNotContain("SanApp.Application", referencedAssemblies);
        Assert.DoesNotContain("SanApp.Infrastructure", referencedAssemblies);
        Assert.DoesNotContain("SanApp.Web", referencedAssemblies);
    }

    [Fact]
    public void Application_and_web_do_not_reference_ef_core_or_the_infrastructure_layer()
    {
        var applicationAssemblies = GetReferencedAssemblyNames(typeof(SanApp.Application.DependencyInjection).Assembly);
        var webAssemblies = GetReferencedAssemblyNames(Assembly.Load("SanApp.Web"));

        Assert.DoesNotContain("SanApp.Infrastructure", applicationAssemblies);
        Assert.DoesNotContain("Microsoft.EntityFrameworkCore", applicationAssemblies);
        Assert.DoesNotContain("Microsoft.EntityFrameworkCore", webAssemblies);
        Assert.Contains("Microsoft.EntityFrameworkCore", GetReferencedAssemblyNames(typeof(AppDbContext).Assembly));
    }

    private static HashSet<string> GetReferencedAssemblyNames(Assembly assembly) => assembly
        .GetReferencedAssemblies()
        .Select(reference => reference.Name!)
        .ToHashSet(StringComparer.Ordinal);
}
