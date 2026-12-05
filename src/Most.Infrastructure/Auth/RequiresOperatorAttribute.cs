using Microsoft.AspNetCore.Authorization;

namespace Most.Infrastructure.Auth;

/// <summary>Only the operator (<c>ActorKind.Operator</c>) may call the action; others get 403 <c>identity.operator_only</c>.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true, AllowMultiple = false)]
public sealed class RequiresOperatorAttribute : AuthorizeAttribute
{
    public const string PolicyName = "operator";

    public RequiresOperatorAttribute()
        : base(PolicyName)
    {
    }
}
