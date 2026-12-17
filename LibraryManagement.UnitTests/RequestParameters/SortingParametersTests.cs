using LibraryManagement.Api.RequestParameters;
using LibraryManagement.Api.RequestParameters.Enums;

namespace LibraryManagement.UnitTests.RequestParameters;

/// <summary>
/// 验证泛型排序参数 <c>SortingParameters&lt;TSortBy&gt;</c> 在未提供查询值时的默认状态：
/// 排序字段为 <c>null</c>，排序方向默认为升序 <c>SortDirection.Asc</c>。
/// </summary>
[TestFixture]
internal class SortingParametersTests
{
    /// <summary>
    /// 新建以 <c>LoanSortBy</c> 为排序字段类型的参数对象且不赋任何值时，
    /// <c>SortBy</c> 应保持 <c>null</c>（未指定排序字段），<c>SortDirection</c> 应为 <c>Asc</c>。
    /// </summary>
    [Test]
    public void ShouldHaveNoSortByAndAscendingDirection_WhenNothingIsSet()
    {
        // 使用实际贷款排序枚举实例化，验证属性初始化器为可空字段和值类型方向提供的默认值。
        var cut = new SortingParameters<LoanSortBy>();

        Assert.That(cut.SortBy, Is.Null);
        Assert.That(cut.SortDirection, Is.EqualTo(SortDirection.Asc));
    }
}
