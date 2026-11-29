using System.Reflection;
using FluentValidation;
using Most.Application;
using Most.Core.Errors;

namespace Most.UnitTests.Localization;

/// <summary>
/// Every rule of every validator in Most.Application sets an error code from Most.Core.Errors,
/// so no default FluentValidation message reaches the user.
/// </summary>
public sealed class ValidatorErrorCodeTests
{
    [Fact]
    public void EveryValidationRule_HasErrorCodeFromErrorsClasses()
    {
        var codes = typeof(CommonErrors).Assembly
            .GetTypes()
            .Where(t => t is { IsAbstract: true, IsSealed: true, Namespace: "Most.Core.Errors" })
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.Static))
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToHashSet();

        var validatorTypes = typeof(Extensions).Assembly
            .GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IValidator).IsAssignableFrom(t))
            .ToList();

        // Most.Application has no validators yet, so this passes trivially; it starts checking
        // real rules with the first commands and queries in spec 002.
        var violations = new List<string>();
        foreach (var type in validatorTypes)
        {
            var validator = (IValidator)Activator.CreateInstance(type, nonPublic: true)!;

            foreach (var rule in validator.CreateDescriptor().Rules)
            {
                foreach (var component in rule.Components)
                {
                    if (component.ErrorCode is null || !codes.Contains(component.ErrorCode))
                    {
                        violations.Add(
                            $"{type.FullName}: {rule.PropertyName} ({component.Validator.Name}) → '{component.ErrorCode ?? "<none>"}'");
                    }
                }
            }
        }

        violations.ShouldBeEmpty("Every validation rule needs .WithErrorCode(<Module>Errors.X).");
    }
}
