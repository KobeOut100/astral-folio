using LibraryManagement.Api.CustomResults;
using LibraryManagement.Api.RequestParameters;

namespace LibraryManagement.UnitTests.CustomResults;

/// <summary>
/// 验证 <c>PagedResult&lt;T&gt;</c> 的 <c>TotalPages</c> 计算规则：依据记录总数与分页参数计算并向上取整，
/// 使用已归一化的页大小，且不受当前页条目数量或页码影响。
/// </summary>
[TestFixture]
internal class PagedResultTests
{
    // 表格用例覆盖总量为 0、不足一页、刚好整除、多出 1 条余数以及页大小为 1 和上限 50 等边界。
    // 参数依次为记录总数、请求页大小、期望总页数。
    /// <summary>
    /// 给定记录总数与未越过上限的页大小时，<c>TotalPages</c> 应等于总条数除以页大小后向上取整：
    /// 无记录时为 0，刚好整除时不额外增加一页，存在余数时补足一页。
    /// </summary>
    /// <param name="totalCount">用于构造分页结果的记录总数。</param>
    /// <param name="pageSize">分页参数中设置的页大小。</param>
    /// <param name="expectedTotalPages">按向上取整规则计算出的期望总页数。</param>
    [TestCase(0, 10, 0)]
    [TestCase(1, 10, 1)]
    [TestCase(9, 10, 1)]
    [TestCase(10, 10, 1)]
    [TestCase(11, 10, 2)]
    [TestCase(5, 3, 2)]
    [TestCase(6, 3, 2)]
    [TestCase(7, 1, 7)]
    [TestCase(100, 50, 2)]
    public void TotalPages_ShouldBeRoundedUp(int totalCount, int pageSize, int expectedTotalPages)
    {
        // 条目列表故意留空，让结果只由 TotalCount 与分页参数决定，隔离当前页条目数对总页数的影响。
        var cut = new PagedResult<int>(
            [],
            totalCount,
            new PaginationParameters { PageSize = pageSize });

        Assert.That(cut.TotalPages, Is.EqualTo(expectedTotalPages));
    }

    /// <summary>
    /// 当请求页大小超过上限 1000 时，<c>PaginationParameters</c> 会先将其钳制为 50；
    /// <c>TotalPages</c> 必须按归一化后的 50 计算，使 120 条记录得到 3 页而不是按原始值算出的 1 页。
    /// </summary>
    [Test]
    public void TotalPages_ShouldUseNormalizedPageSize()
    {
        // PageSize 的 setter 会把 1000 截断为 50，这里验证计算公式读取的是该属性的归一化结果。
        var cut = new PagedResult<int>(
            [],
            120,
            new PaginationParameters { PageSize = 1000 });

        Assert.That(cut.TotalPages, Is.EqualTo(3));
    }

    /// <summary>
    /// 总页数只由记录总数和页大小决定：即使当前页仅携带 2 条记录且页码为 3，
    /// 在总数 25、页大小 10 时仍应得到 3 页，而不是按当前条目数或页码推导。
    /// </summary>
    [Test]
    public void TotalPages_ShouldNotDependOnNumberOfItems()
    {
        // 当前页仅放 2 条数据且页码不为 1，用来证明总页数不读取 Items 数量，也不依赖当前页码。
        var cut = new PagedResult<int>(
            [1, 2],
            25,
            new PaginationParameters { PageNumber = 3, PageSize = 10 });

        Assert.That(cut.TotalPages, Is.EqualTo(3));
    }
}
