using System.Reflection;
using Mono.Cecil;
using Mono.Cecil.Cil;
using Most.Core.Exceptions;

namespace Most.ArchitectureTests;

public sealed class LocalizationConventionTests
{
    private const string ValidatorOptionsType = "FluentValidation.DefaultValidatorOptions";
    private const string WithMessageMethod = "WithMessage";

    [Fact]
    public void CoreAndApplication_ShouldNotCallWithMessage()
    {
        var violations = new[] { ArchitectureAssemblies.Core, ArchitectureAssemblies.Application }
            .SelectMany(FindWithMessageCalls)
            .ToList();

        violations.ShouldBeEmpty("Use .WithErrorCode(<Module>Errors.X) instead of .WithMessage(\"text\").");
    }

    [Fact]
    public void ExceptionConstructors_ShouldTakeCodesNotText()
    {
        var violations = ArchitectureAssemblies.All
            .SelectMany(a => a.GetTypes())
            .Where(t => typeof(CustomException).IsAssignableFrom(t))
            .SelectMany(t => t.GetConstructors(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            .Where(c => c.IsPublic || c.IsFamily || c.IsFamilyOrAssembly)
            .SelectMany(c => c.GetParameters()
                .Where(p => p.ParameterType == typeof(string) && !IsCodeParameter(p.Name))
                .Select(p => $"{c.DeclaringType!.FullName}({p.Name})"))
            .ToList();

        violations.ShouldBeEmpty("Exception constructors take message codes (parameters named 'code' or '...Code').");
    }

    private static bool IsCodeParameter(string? name)
        => name is not null && (name == "code" || name.EndsWith("Code", StringComparison.Ordinal));

    private static IEnumerable<string> FindWithMessageCalls(Assembly assembly)
    {
        using var module = ModuleDefinition.ReadModule(assembly.Location);

        foreach (var type in module.GetTypes())
        {
            foreach (var method in type.Methods.Where(m => m.HasBody))
            {
                foreach (var instruction in method.Body.Instructions)
                {
                    if (instruction.OpCode.FlowControl == FlowControl.Call
                        && instruction.Operand is MethodReference { Name: WithMessageMethod } called
                        && called.DeclaringType.FullName == ValidatorOptionsType)
                    {
                        yield return $"{type.FullName}.{method.Name}";
                    }
                }
            }
        }
    }
}
