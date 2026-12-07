using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Most.Infrastructure.Auth;

namespace Most.ArchitectureTests;

public sealed class ControllerConventionTests
{
    /// <summary>
    /// The attributes that declare who may call an action. Exact types: a custom [Authorize] subclass
    /// does not count unless it is listed here. [Authorize] = every signed-in user.
    /// </summary>
    private static readonly Type[] AccessAttributes =
        [
            typeof(AllowAnonymousAttribute),
            typeof(AuthorizeAttribute),
            typeof(RequiresOperatorAttribute),
            typeof(RequiresPermissionAttribute)
        ];

    private const string IdentityControllersNamespace = "Most.Api.Controllers.Identity";

    [Fact]
    public void ControllerActions_ShouldDeclareAccess()
    {
        var actions = ControllerActions();

        actions.ShouldNotBeEmpty();

        var violations = actions
            .Where(m => !m.GetCustomAttributes(inherit: true).Any(IsAccessAttribute))
            .Select(m => $"{m.DeclaringType!.FullName}.{m.Name}")
            .ToList();

        violations.ShouldBeEmpty(
            "Every controller action needs [RequiresPermission], [RequiresOperator], [Authorize] or [AllowAnonymous].");
    }

    [Fact]
    public void PlainAuthorize_ShouldBeUsedOnlyInIdentityControllers()
    {
        // [Authorize] means "any signed-in user". Outside the account endpoints every action must state
        // a permission, the operator, or anonymous access.
        var violations = ControllerActions()
            .Where(m => m.DeclaringType!.Namespace != IdentityControllersNamespace)
            .Where(m => HasExactAuthorize(m) || HasExactAuthorize(m.DeclaringType!))
            .Select(m => $"{m.DeclaringType!.FullName}.{m.Name}")
            .ToList();

        violations.ShouldBeEmpty(
            "Outside Controllers/Identity use [RequiresPermission], [RequiresOperator] or [AllowAnonymous] instead of [Authorize].");
    }

    [Fact]
    public void OperatorControllers_ShouldRequireOperator()
    {
        var violations = ControllerActions()
            .Where(m => m.DeclaringType!.Namespace == "Most.Api.Controllers.Operator")
            .Where(m => m.GetCustomAttribute<RequiresOperatorAttribute>() is null
                && m.DeclaringType!.GetCustomAttribute<RequiresOperatorAttribute>() is null)
            .Select(m => $"{m.DeclaringType!.FullName}.{m.Name}")
            .ToList();

        violations.ShouldBeEmpty("Operator Center actions need [RequiresOperator].");
    }

    private static List<MethodInfo> ControllerActions()
        => ArchitectureAssemblies.Api
            .GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ControllerBase).IsAssignableFrom(t))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(m => !m.IsSpecialName && m.GetCustomAttribute<NonActionAttribute>() is null)
            .ToList();

    /// <summary>Modules whose controllers work inside a workspace (routes api/workspaces/{workspaceId}/...).</summary>
    private static readonly string[] WorkspaceModuleNamespaces =
        [
            "Most.Api.Controllers.Workspaces",
            "Most.Api.Controllers.Content"
        ];

    [Fact]
    public void WorkspaceControllers_ShouldRequirePermission()
    {
        var actions = ControllerActions()
            .Where(m => WorkspaceModuleNamespaces.Contains(m.DeclaringType!.Namespace))
            .ToList();

        actions.Select(m => m.DeclaringType!.Namespace).Distinct().Order()
            .ShouldBe(WorkspaceModuleNamespaces.Order(), "Every workspace module listed here has controllers.");

        var violations = actions
            .Where(m => m.GetCustomAttributes<RequiresPermissionAttribute>().Any() is false)
            .Select(m => $"{m.DeclaringType!.FullName}.{m.Name}")
            .ToList();

        violations.ShouldBeEmpty("Workspace actions need [RequiresPermission(Area, PermissionAction)].");
    }

    private static bool HasExactAuthorize(MemberInfo member)
        => member.GetCustomAttributes(inherit: true).Any(a => a.GetType() == typeof(AuthorizeAttribute));

    private static bool IsAccessAttribute(object attribute)
        => AccessAttributes.Contains(attribute.GetType());
}
