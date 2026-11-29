using MediatR;

namespace Most.ArchitectureTests;

public sealed class MediatRConventionTests
{
    private static readonly Type[] HandlerInterfaces = [typeof(IRequestHandler<,>), typeof(IRequestHandler<>)];
    private static readonly Type[] RequestInterfaces = [typeof(IRequest<>), typeof(IRequest)];

    [Fact]
    public void Handlers_ShouldBeInternalSealed()
    {
        var handlers = ArchitectureAssemblies.Application
            .GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && Implements(t, HandlerInterfaces))
            .ToList();

        handlers.ShouldNotBeEmpty();

        var violations = handlers
            .Where(t => t.IsPublic || t.IsNestedPublic || !t.IsSealed)
            .Select(t => t.FullName)
            .ToList();

        violations.ShouldBeEmpty("Handlers must be internal sealed classes.");
    }

    [Fact]
    public void CommandsAndQueries_ShouldBeSealedRecords()
    {
        var requests = ArchitectureAssemblies.Application
            .GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && Implements(t, RequestInterfaces))
            .ToList();

        requests.ShouldNotBeEmpty();

        var violations = requests
            .Where(t => !t.IsSealed || !IsRecord(t))
            .Select(t => t.FullName)
            .ToList();

        violations.ShouldBeEmpty("Commands and queries must be sealed records.");
    }

    private static bool Implements(Type type, Type[] interfaces)
        => type.GetInterfaces().Any(i => interfaces.Contains(i.IsGenericType ? i.GetGenericTypeDefinition() : i));

    // The compiler emits a hidden clone method only for record types.
    private static bool IsRecord(Type type) => type.GetMethod("<Clone>$") is not null;
}
