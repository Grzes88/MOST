using Microsoft.EntityFrameworkCore;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Most.Application.Abstractions;
using Most.Core.Common;
using Most.Core.Entities.Content;
using Most.Infrastructure.DAL;

namespace Most.ArchitectureTests;

public sealed class WorkspaceIsolationConventionTests
{
    private const string QueryableExtensionsType = "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions";
    private const string IgnoreQueryFiltersMethod = "IgnoreQueryFilters";
    private const string OperatorFeaturesNamespace = "Most.Application.Features.Operator";

    [Fact]
    public void WorkspaceOwnedEntities_HaveWorkspaceFilter()
    {
        var options = new DbContextOptionsBuilder<MostDbContext>()
            .UseNpgsql("Host=localhost;Database=model_only")
            .UseSnakeCaseNamingConvention()
            .Options;
        using var db = new MostDbContext(options, new NoExecutionContext());

        // Builds the model only; no database connection is opened.
        var workspaceOwned = db.Model.GetEntityTypes()
            .Where(t => typeof(IWorkspaceOwned).IsAssignableFrom(t.ClrType))
            .ToList();

        // The Content module is the first with workspace data; its entities must be in the model.
        new[] { typeof(ContentItem), typeof(ContentCategory), typeof(ContentSlugRedirect) }
            .ShouldBeSubsetOf(workspaceOwned.Select(t => t.ClrType));

        var violations = workspaceOwned
            .Where(t => t.GetDeclaredQueryFilters().All(f => f.Key != MostDbContext.WorkspaceFilter))
            .Select(t => t.ClrType.FullName)
            .ToList();

        violations.ShouldBeEmpty("Every IWorkspaceOwned entity needs the workspace query filter.");
    }

    [Fact]
    public void IgnoreQueryFilters_OnlyInOperatorFeatures()
    {
        var violations = ArchitectureAssemblies.All
            .SelectMany(FindIgnoreQueryFiltersCalls)
            .Where(owner => !owner.StartsWith(OperatorFeaturesNamespace + ".", StringComparison.Ordinal))
            .ToList();

        violations.ShouldBeEmpty("IgnoreQueryFilters() is allowed only in Most.Application.Features.Operator.");
    }

    private static IEnumerable<string> FindIgnoreQueryFiltersCalls(System.Reflection.Assembly assembly)
    {
        using var module = ModuleDefinition.ReadModule(assembly.Location);

        foreach (var type in module.GetTypes())
        {
            foreach (var method in type.Methods.Where(m => m.HasBody))
            {
                if (method.Body.Instructions.Any(i =>
                        i.OpCode.FlowControl == FlowControl.Call
                        && i.Operand is MethodReference { Name: IgnoreQueryFiltersMethod } called
                        && called.DeclaringType.FullName == QueryableExtensionsType))
                {
                    // Lambdas and async state machines are nested types; their namespace is the outermost type's.
                    yield return OutermostType(type).FullName;
                }
            }
        }
    }

    private static TypeDefinition OutermostType(TypeDefinition type)
    {
        while (type.DeclaringType is not null)
        {
            type = type.DeclaringType;
        }

        return type;
    }

    private sealed class NoExecutionContext : IExecutionContext
    {
        public bool HasActor => false;

        public Actor Actor => throw new InvalidOperationException();

        public WorkspaceScope Workspace => WorkspaceScope.None;

        public string? PreferredLanguage => null;

        public bool Can(Most.Core.Enums.Area area, Most.Core.Enums.PermissionAction action) => false;
    }
}
