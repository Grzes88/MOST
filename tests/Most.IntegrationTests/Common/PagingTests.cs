using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Most.Application.Common;
using Most.Infrastructure.DAL;

namespace Most.IntegrationTests.Common;

[Collection(ApiCollection.Name)]
public sealed class PagingTests(MostApiFactory factory)
{
    [Fact]
    public async Task ToPagedResultAsync_ReturnsRequestedPageOfOrderedQuery()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MostDbContext>();

        var result = await db.Database
            .SqlQuery<int>($"SELECT generate_series(1, 25) AS \"Value\"")
            .OrderByDescending(n => n)
            .ToPagedResultAsync(n => n * 10, page: 2, pageSize: 10, ct);

        result.Items.ShouldBe([150, 140, 130, 120, 110, 100, 90, 80, 70, 60]);
        result.TotalCount.ShouldBe(25);
        result.TotalPages.ShouldBe(3);
    }

    [Fact]
    public async Task ToPagedResultAsync_ClampsPageSizeToMaximum()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MostDbContext>();

        var result = await db.Database
            .SqlQuery<int>($"SELECT generate_series(1, 150) AS \"Value\"")
            .OrderBy(n => n)
            .ToPagedResultAsync(n => n, page: 1, pageSize: 500, ct);

        result.PageSize.ShouldBe(QueryableExtensions.MaxPageSize);
        result.Items.Count.ShouldBe(QueryableExtensions.MaxPageSize);
    }
}
