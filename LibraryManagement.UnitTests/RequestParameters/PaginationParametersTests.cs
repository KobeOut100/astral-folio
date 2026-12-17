using LibraryManagement.Api.RequestParameters;

namespace LibraryManagement.UnitTests.RequestParameters;

/// <summary>
/// 验证 <c>PaginationParameters</c> 的默认值与 setter 归一化规则：
/// 页码默认 1 且所有小于 1 的输入都归一为 1，正整数原样保留；
/// 页大小默认 10，取值范围被钳制在 1 到 50（含两端），且两个属性互不影响。
/// </summary>
[TestFixture]
internal class PaginationParametersTests
{
    /// <summary>
    /// 未设置任何属性时，新建的分页参数应使用公开常量定义的默认页码 1 与默认页大小 10。
    /// </summary>
    [Test]
    public void ShouldHaveDefaultValues_WhenNothingIsSet()
    {
        var cut = new PaginationParameters();

        Assert.That(cut.PageNumber, Is.EqualTo(PaginationParameters.DefaultPageNumber));
        Assert.That(cut.PageSize, Is.EqualTo(PaginationParameters.DefaultPageSize));
    }

    // 页码没有上限约束，表格用例覆盖下界 1、普通值 2、较大的 1000 以及 int.MaxValue。
    /// <summary>
    /// 当页码为正整数时，setter 应原样保留输入值，包括 1000 和 <c>int.MaxValue</c> 这类较大页码，
    /// 不会进行上限截断。
    /// </summary>
    /// <param name="pageNumber">待设置的正整数页码。</param>
    [TestCase(1)]
    [TestCase(2)]
    [TestCase(1000)]
    [TestCase(int.MaxValue)]
    public void PageNumber_ShouldBeKept_WhenItIsPositive(int pageNumber)
    {
        var cut = new PaginationParameters { PageNumber = pageNumber };

        Assert.That(cut.PageNumber, Is.EqualTo(pageNumber));
    }

    // 覆盖 0、负数和 int.MinValue，确认所有小于最小页码 1 的输入都归一为 1。
    /// <summary>
    /// 当页码为 0 或任意负数（包括 <c>int.MinValue</c>）时，setter 应将其归一为最小页码 1。
    /// </summary>
    /// <param name="pageNumber">待设置的零值或负数页码。</param>
    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(int.MinValue)]
    public void PageNumber_ShouldBeSetToOne_WhenItIsNotPositive(int pageNumber)
    {
        var cut = new PaginationParameters { PageNumber = pageNumber };

        Assert.That(cut.PageNumber, Is.EqualTo(1));
    }

    // 页大小合法区间是 1 到 50；用例覆盖下界、默认值、上界前一值与上界。
    /// <summary>
    /// 当页大小处于合法范围 1 到 50（含下界 1 与上界 50）时，setter 应原样保留该值。
    /// </summary>
    /// <param name="pageSize">处于允许范围内的页大小。</param>
    [TestCase(1)]
    [TestCase(10)]
    [TestCase(49)]
    [TestCase(50)]
    public void PageSize_ShouldBeKept_WhenItIsWithinAllowedRange(int pageSize)
    {
        var cut = new PaginationParameters { PageSize = pageSize };

        Assert.That(cut.PageSize, Is.EqualTo(pageSize));
    }

    // 覆盖 0、负数和 int.MinValue，确认过小页大小被钳制为最小页大小 1。
    /// <summary>
    /// 当页大小为 0 或任意负数（包括 <c>int.MinValue</c>）时，setter 应将其下限钳制为 1，
    /// 而不是回退到默认页大小 10。
    /// </summary>
    /// <param name="pageSize">待设置的非正数页大小。</param>
    [TestCase(0)]
    [TestCase(-1)]
    [TestCase(int.MinValue)]
    public void PageSize_ShouldBeSetToOne_WhenItIsNotPositive(int pageSize)
    {
        var cut = new PaginationParameters { PageSize = pageSize };

        Assert.That(cut.PageSize, Is.EqualTo(1));
    }

    // 覆盖刚超过上限的 51、较大的 1000 与 int.MaxValue，确认超过 50 的页大小都被封顶为 50。
    /// <summary>
    /// 当页大小超过上限 50 时，setter 应将其钳制为 50，包括刚好越界的 51 以及极大的输入值。
    /// </summary>
    /// <param name="pageSize">超过 50 的页大小。</param>
    [TestCase(51)]
    [TestCase(1000)]
    [TestCase(int.MaxValue)]
    public void PageSize_ShouldBeCappedAtFifty_WhenItIsTooLarge(int pageSize)
    {
        var cut = new PaginationParameters { PageSize = pageSize };

        Assert.That(cut.PageSize, Is.EqualTo(50));
    }

    /// <summary>
    /// 同时设置越下界的页码与越上界的页大小时，页码应被归一为 1、页大小应被封顶为 50，
    /// 说明两个属性的归一化规则彼此独立且同时生效。
    /// </summary>
    [Test]
    public void PageNumberAndPageSize_ShouldBeNormalizedIndependently()
    {
        // 一次赋值同时触发两个 setter：页码按最小值修正，页大小按最大值截断，互不干扰。
        var cut = new PaginationParameters { PageNumber = -3, PageSize = 100 };

        Assert.That(cut.PageNumber, Is.EqualTo(1));
        Assert.That(cut.PageSize, Is.EqualTo(50));
    }
}
