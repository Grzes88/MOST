using Most.Application.Common;

namespace Most.UnitTests.Application;

public sealed class QueryableExtensionsTests
{
    private static readonly IQueryable<int> Numbers = Enumerable.Range(1, 10).AsQueryable();

    [Fact]
    public void WhereIf_WithTrueCondition_AppliesPredicate()
        => Numbers.WhereIf(true, n => n > 8).ShouldBe([9, 10]);

    [Fact]
    public void WhereIf_WithFalseCondition_ReturnsAllItems()
        => Numbers.WhereIf(false, n => n > 8).Count().ShouldBe(10);

    [Fact]
    public void PagedResult_CalculatesTotalPages()
        => new PagedResult<int>([], Page: 1, PageSize: 20, TotalCount: 41).TotalPages.ShouldBe(3);
}
