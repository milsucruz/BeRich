using ArchUnitNET.Domain;
using ArchUnitNET.Loader;
using ArchUnitNET.xUnitV3;

using static ArchUnitNET.Fluent.ArchRuleDefinition;

namespace BeRich.ArchitectureTests;

public class LayerDependencyTests
{
    private static readonly System.Reflection.Assembly _domain = typeof(Domain.AssemblyReference).Assembly;
    private static readonly System.Reflection.Assembly _application = typeof(Application.DependencyInjection).Assembly;
    private static readonly System.Reflection.Assembly _infrastructure = typeof(Infrastructure.DependencyInjection).Assembly;
    private static readonly System.Reflection.Assembly _api = typeof(Program).Assembly;

    private static readonly Architecture _architecture = new ArchLoader()
        .LoadAssemblies(_domain, _application, _infrastructure, _api)
        .Build();

    [Fact]
    public void Domain_does_not_depend_on_other_layers()
    {
        AssertNoDependency(_domain, _application, _infrastructure, _api);
    }

    [Fact]
    public void Application_does_not_depend_on_outer_layers()
    {
        AssertNoDependency(_application, _infrastructure, _api);
    }

    [Fact]
    public void Infrastructure_does_not_depend_on_api()
    {
        AssertNoDependency(_infrastructure, _api);
    }

    // docs/architecture.md: Api uses Infrastructure only to register services, for sign-in (the
    // Identity user) and for the server commands. Anything else must go through Application.
    [Fact]
    public void Api_uses_only_the_allowed_parts_of_infrastructure()
    {
        Types().That().ResideInAssembly(_api)
            .Should().NotDependOnAny(Types().That().ResideInAssembly(_infrastructure)
                .And().DoNotResideInNamespace("BeRich.Infrastructure")
                .And().DoNotResideInNamespace("BeRich.Infrastructure.Common.Identity")
                .And().DoNotResideInNamespace("BeRich.Infrastructure.Common.Persistence"))
            .Check(_architecture);
    }

    [Fact]
    public void Domain_references_only_the_base_class_library()
    {
        // A name prefix is not enough: NuGet packages such as System.Reactive also start with "System".
        string runtimeDirectory = Path.GetDirectoryName(typeof(object).Assembly.Location)!;

        string[] external = _domain.GetReferencedAssemblies()
            .Select(reference => reference.Name!)
            .Where(name => !File.Exists(Path.Combine(runtimeDirectory, $"{name}.dll")))
            .ToArray();

        Assert.Empty(external);
    }

    private static void AssertNoDependency(
        System.Reflection.Assembly source,
        params System.Reflection.Assembly[] forbidden)
    {
        foreach (System.Reflection.Assembly target in forbidden)
        {
            Types().That().ResideInAssembly(source)
                .Should().NotDependOnAny(Types().That().ResideInAssembly(target))
                .Check(_architecture);
        }
    }
}
