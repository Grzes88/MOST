using MediatR;
using Most.Core.Exceptions;

namespace Most.IntegrationTests.TestEndpoints;

/// <summary>Test-only query that never finds its item, to exercise the localized 404 response.</summary>
public static class GetTestItem
{
    public sealed record Query(Guid Id) : IRequest<Guid>;

    internal sealed class Handler : IRequestHandler<Query, Guid>
    {
        public Task<Guid> Handle(Query query, CancellationToken ct)
            => throw new NotFoundException<TestItem>(query.Id);
    }

    internal sealed class TestItem;
}
