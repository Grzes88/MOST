using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.RateLimiting;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Most.Api.Controllers.Identity;
using Most.Api.Controllers.Platform;
using Most.Application.Abstractions;
using Most.Infrastructure.Auth;
using Most.Infrastructure.Hosting;

namespace Most.ArchitectureTests;

/// <summary>
/// The public Delivery API (spec 005d) is the only anonymous part of the API besides signing in and health:
/// read-only, its own rate limit, no CORS, and handlers that see only the workspace filter.
/// </summary>
public sealed class DeliveryConventionTests
{
    // Delivery lives in each module that publishes something: Controllers/<Module>/Delivery, Features/<Module>/Delivery.
    private const string DeliveryControllersPattern = @"^Most\.Api\.Controllers\.[A-Za-z]+\.Delivery$";
    private const string DeliveryFeaturesPattern = @"^Most\.Application\.Features\.[A-Za-z]+\.Delivery(\.|$)";

    /// <summary>Anonymous actions outside Delivery: signing in, refreshing the session and the health check.</summary>
    private static readonly string[] AnonymousExceptions =
        [
            $"{typeof(AccountController).FullName}.{nameof(AccountController.SignIn)}",
            $"{typeof(AccountController).FullName}.{nameof(AccountController.Refresh)}",
            $"{typeof(HealthController).FullName}.{nameof(HealthController.GetHealth)}"
        ];

    [Fact]
    public void AllowAnonymous_OnlyOnDeliveryAndKnownExceptions()
    {
        var violations = ControllerActions()
            .Where(m => m.GetCustomAttribute<AllowAnonymousAttribute>() is not null
                || m.DeclaringType!.GetCustomAttribute<AllowAnonymousAttribute>() is not null)
            .Where(m => !IsDeliveryController(m))
            .Select(Name)
            .Except(AnonymousExceptions)
            .ToList();

        violations.ShouldBeEmpty("[AllowAnonymous] is allowed only on Delivery controllers, sign-in, refresh and health.");
    }

    [Fact]
    public void DeliveryControllers_AreAnonymousReadOnly_WithOwnRateLimit_AndNoCors()
    {
        var actions = ControllerActions().Where(IsDeliveryController).ToList();
        actions.ShouldNotBeEmpty();

        var violations = new List<string>();
        foreach (var action in actions)
        {
            var controller = action.DeclaringType!;
            var methods = action.GetCustomAttributes<HttpMethodAttribute>().SelectMany(a => a.HttpMethods).Distinct().ToList();
            var rateLimit = action.GetCustomAttribute<EnableRateLimitingAttribute>() ?? controller.GetCustomAttribute<EnableRateLimitingAttribute>();

            if (action.GetCustomAttribute<AllowAnonymousAttribute>() is null)
            {
                violations.Add($"{Name(action)}: needs [AllowAnonymous]");
            }

            if (methods.Count == 0 || methods.Any(m => m != "GET"))
            {
                violations.Add($"{Name(action)}: only GET");
            }

            if (rateLimit?.PolicyName != RateLimitPolicies.Delivery)
            {
                violations.Add($"{Name(action)}: needs [EnableRateLimiting(RateLimitPolicies.Delivery)]");
            }

            if (controller.GetCustomAttribute<DisableCorsAttribute>() is null || controller.GetCustomAttribute<DeliveryCacheAttribute>() is null)
            {
                violations.Add($"{Name(action)}: the controller needs [DisableCors] and [DeliveryCache]");
            }

            if (controller.GetCustomAttribute<RouteAttribute>()?.Template.StartsWith("api/delivery/{workspaceSlug}/", StringComparison.Ordinal) != true)
            {
                violations.Add($"{Name(action)}: route api/delivery/{{workspaceSlug}}/...");
            }
        }

        violations.ShouldBeEmpty();
    }

    [Fact]
    public void DeliveryFeatures_UseOnlyTheWorkspaceFilter_AndNoActor()
    {
        using var module = ModuleDefinition.ReadModule(ArchitectureAssemblies.Application.Location);
        var delivery = module.GetTypes()
            .Where(t => Regex.IsMatch(OutermostType(t).Namespace ?? string.Empty, DeliveryFeaturesPattern))
            .ToList();
        delivery.ShouldNotBeEmpty();

        var violations = delivery
            .SelectMany(t => t.Methods.Where(m => m.HasBody).Select(m => (Type: t, Method: m)))
            .SelectMany(x => x.Method.Body.Instructions
                .Where(i => i.OpCode.FlowControl == FlowControl.Call && i.Operand is MethodReference)
                .Select(i => (MethodReference)i.Operand)
                .Where(IsForbidden)
                .Select(called => $"{OutermostType(x.Type).FullName}: {called.DeclaringType.Name}.{called.Name}"))
            .Distinct()
            .ToList();

        violations.ShouldBeEmpty(
            "Delivery reads published content under the workspace filter: no IgnoreQueryFilters(), and the reader is anonymous (no context.Actor).");
    }

    private static bool IsForbidden(MethodReference called)
        => (called.Name == "IgnoreQueryFilters"
                && called.DeclaringType.FullName == "Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions")
            || (called.Name == $"get_{nameof(IExecutionContext.Actor)}"
                && called.DeclaringType.FullName == typeof(IExecutionContext).FullName);

    private static TypeDefinition OutermostType(TypeDefinition type)
    {
        while (type.DeclaringType is not null)
        {
            type = type.DeclaringType;
        }

        return type;
    }

    private static bool IsDeliveryController(MethodInfo method)
        => Regex.IsMatch(method.DeclaringType!.Namespace ?? string.Empty, DeliveryControllersPattern);

    private static string Name(MethodInfo method) => $"{method.DeclaringType!.FullName}.{method.Name}";

    private static List<MethodInfo> ControllerActions()
        => ArchitectureAssemblies.Api
            .GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(ControllerBase).IsAssignableFrom(t))
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(m => !m.IsSpecialName && m.GetCustomAttribute<NonActionAttribute>() is null)
            .ToList();
}
