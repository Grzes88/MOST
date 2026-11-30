using System.Reflection;
using Microsoft.AspNetCore.Mvc;

namespace Most.ArchitectureTests;

public sealed class ControllerConventionTests
{
    // Matched by name until the real attribute types are checked (spec 002).
    // [Authorize] marks actions open to every signed-in user.
    private static readonly string[] AccessAttributeNames =
        ["RequiresPermissionAttribute", "RequiresOperatorAttribute", "AllowAnonymousAttribute", "AuthorizeAttribute"];

    [Fact]
    public void ControllerActions_ShouldDeclareRequiresPermissionOrAllowAnonymous()
    {
        var actions = ArchitectureAssemblies.Api
            .GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ControllerBase).IsAssignableFrom(t))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(m => !m.IsSpecialName && m.GetCustomAttribute<NonActionAttribute>() is null)
            .ToList();

        actions.ShouldNotBeEmpty();

        var violations = actions
            .Where(m => !m.GetCustomAttributes(inherit: true).Any(a => AccessAttributeNames.Contains(a.GetType().Name)))
            .Select(m => $"{m.DeclaringType!.FullName}.{m.Name}")
            .ToList();

        violations.ShouldBeEmpty("Every controller action needs [RequiresPermission] or [AllowAnonymous].");
    }
}
