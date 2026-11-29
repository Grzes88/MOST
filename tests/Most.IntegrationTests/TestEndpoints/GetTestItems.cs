using FluentValidation;
using MediatR;
using Most.Core.Errors;

namespace Most.IntegrationTests.TestEndpoints;

/// <summary>Test-only paged query with the standard paging rules, to exercise localized validation errors.</summary>
public static class GetTestItems
{
    public sealed record Query(int Page = 1, int PageSize = 20) : IRequest<int>;

    public sealed class Validator : AbstractValidator<Query>
    {
        public Validator()
        {
            RuleFor(x => x.Page)
                .GreaterThan(0).WithErrorCode(CommonErrors.PageInvalid);
            RuleFor(x => x.PageSize)
                .InclusiveBetween(1, 100).WithErrorCode(CommonErrors.PageSizeInvalid);
        }
    }

    internal sealed class Handler : IRequestHandler<Query, int>
    {
        public Task<int> Handle(Query query, CancellationToken ct) => Task.FromResult(0);
    }
}
