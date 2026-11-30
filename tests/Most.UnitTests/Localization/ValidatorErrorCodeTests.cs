using System.Reflection;
using FluentValidation;
using FluentValidation.Validators;
using Microsoft.Extensions.DependencyInjection;
using Most.Application;
using Most.Application.Abstractions;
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

        validatorTypes.ShouldNotBeEmpty();

        // Validators may depend on services (e.g. supported languages); stubs are enough to read their rules.
        using var services = new ServiceCollection()
            .AddSingleton<ISupportedLanguages, AnyLanguage>()
            .BuildServiceProvider();

        var violations = new List<string>();
        foreach (var type in validatorTypes)
        {
            var validator = (IValidator)ActivatorUtilities.CreateInstance(services, type);

            foreach (var rule in validator.CreateDescriptor().Rules)
            {
                foreach (var component in rule.Components)
                {
                    // A nested validator (SetValidator) reports with its own rules; it is a validator
                    // type in the assembly too, so it is checked on its own. Inline ChildRules are not allowed.
                    if (component.Validator is IChildValidatorAdaptor adaptor)
                    {
                        // ChildRules builds an internal ChildRulesContainer<T>; its inline rules are not checked here.
                        if (adaptor.ValidatorType.IsGenericType
                            && adaptor.ValidatorType.GetGenericTypeDefinition().Name == "ChildRulesContainer`1")
                        {
                            violations.Add($"{type.FullName}: {rule.PropertyName} uses ChildRules; use a named validator class.");
                        }

                        continue;
                    }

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

    private sealed class AnyLanguage : ISupportedLanguages
    {
        public string DefaultLanguage => "pl";

        public bool IsSupported(string language) => true;
    }
}
