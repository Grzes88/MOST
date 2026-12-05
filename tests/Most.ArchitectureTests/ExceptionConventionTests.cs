using Most.Core.Exceptions;

namespace Most.ArchitectureTests;

public sealed class ExceptionConventionTests
{
    [Fact]
    public void Exceptions_ShouldInheritFromCustomException()
    {
        var exceptions = ArchitectureAssemblies.All
            .SelectMany(a => a.GetTypes())
            .Where(t => t.IsClass && typeof(Exception).IsAssignableFrom(t))
            .ToList();

        exceptions.ShouldNotBeEmpty();

        var violations = exceptions
            .Where(t => t != typeof(CustomException) && !typeof(CustomException).IsAssignableFrom(t))
            .Select(t => t.FullName)
            .ToList();

        violations.ShouldBeEmpty("Exceptions must inherit from CustomException.");
    }
}
