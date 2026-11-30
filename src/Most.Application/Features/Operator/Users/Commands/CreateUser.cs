using FluentValidation;
using MediatR;
using Most.Application.Abstractions;
using Most.Core.Entities.Identity;
using Most.Core.Errors;

namespace Most.Application.Features.Operator.Users.Commands;

/// <summary>The operator creates an account with a temporary password (no public registration).</summary>
public static class CreateUser
{
    public sealed record Command(string Email, string DisplayName, string Password) : IRequest<Guid>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(x => x.Email)
                .Cascade(CascadeMode.Stop)
                .NotEmpty().WithErrorCode(IdentityErrors.EmailRequired)
                .EmailAddress().WithErrorCode(IdentityErrors.EmailInvalid)
                .MaximumLength(User.EmailMaxLength).WithErrorCode(IdentityErrors.EmailInvalid);

            // Stop after the first failure: an empty name gets "required", not a length message without its values.
            RuleFor(x => x.DisplayName)
                .Cascade(CascadeMode.Stop)
                .NotEmpty().WithErrorCode(IdentityErrors.DisplayNameRequired)
                .Length(User.DisplayNameMinLength, User.DisplayNameMaxLength).WithErrorCode(IdentityErrors.DisplayNameLength);

            RuleFor(x => x.Password)
                .NotEmpty().WithErrorCode(IdentityErrors.PasswordRequired);
        }
    }

    internal sealed class Handler(IIdentityService identity) : IRequestHandler<Command, Guid>
    {
        public Task<Guid> Handle(Command command, CancellationToken ct)
            => identity.CreateUserAsync(command.Email, command.DisplayName, command.Password, isOperator: false, ct);
    }
}
