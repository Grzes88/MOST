using System.Reflection;
using NetArchTest.Rules;

namespace Most.ArchitectureTests;

public sealed class ProjectDependencyTests
{
    private const string CoreAssembly = "Most.Core";
    private const string ApplicationAssembly = "Most.Application";
    private const string InfrastructureAssembly = "Most.Infrastructure";
    private const string ApiAssembly = "Most.Api";

    [Fact]
    public void Core_ShouldNotDependOnOtherProjectsOrFrameworks()
    {
        AssertNoDependencies(
            CoreAssembly,
            ApplicationAssembly,
            InfrastructureAssembly,
            ApiAssembly,
            "Microsoft.EntityFrameworkCore",
            "Microsoft.AspNetCore",
            "MediatR",
            "FluentValidation");
    }

    [Fact]
    public void Application_ShouldNotDependOnInfrastructureOrAspNetCore()
    {
        AssertNoDependencies(
            ApplicationAssembly,
            InfrastructureAssembly,
            ApiAssembly,
            "Microsoft.AspNetCore");
    }

    [Fact]
    public void Infrastructure_ShouldNotDependOnApi()
    {
        AssertNoDependencies(InfrastructureAssembly, ApiAssembly);
    }

    private static void AssertNoDependencies(string assemblyName, params string[] forbidden)
    {
        var assembly = Assembly.Load(assemblyName);

        var referenced = assembly
            .GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(name => forbidden.Any(f => name == f || name.StartsWith(f + ".", StringComparison.Ordinal)))
            .ToList();

        referenced.ShouldBeEmpty($"{assemblyName} references forbidden assemblies.");

        var result = Types
            .InAssembly(assembly)
            .ShouldNot()
            .HaveDependencyOnAny(forbidden)
            .GetResult();

        result.IsSuccessful.ShouldBeTrue(
            $"{assemblyName} has forbidden dependencies: {string.Join(", ", result.FailingTypeNames ?? [])}");
    }
}
