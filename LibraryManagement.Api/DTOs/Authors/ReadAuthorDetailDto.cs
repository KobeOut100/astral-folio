namespace LibraryManagement.Api.DTOs.Authors;

/// <summary>
/// 作者详情响应 DTO，包含作者基本信息和该作者关联的图书摘要列表。
/// </summary>
/// <remarks>
/// 仅用于响应输出，不参与请求验证；查询详情、更新和 PATCH 后返回该类型，创建作者后也会返回（此时图书列表为空）。
/// 属性上的 <c>required</c> 约束映射生成代码必须赋值。
/// </remarks>
public record ReadAuthorDetailDto
{
    /// <summary>
    /// 作者主键。
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// 作者的名字（名）。
    /// </summary>
    public required string FirstName { get; init; }

    /// <summary>
    /// 作者的姓氏。
    /// </summary>
    public required string LastName { get; init; }

    /// <summary>
    /// 作者的出生年份；未知时为 <c>null</c>。
    /// </summary>
    public int? YearOfBirth { get; init; }

    /// <summary>
    /// 该作者关联的图书摘要集合；没有关联图书时为空集合。
    /// </summary>
    /// <remarks>
    /// 默认初始化为空集合，避免无图书时产生 <c>null</c>。由服务层查询时通过 Include 加载，
    /// 并按图书主键升序排列；Mapperly 将 <c>Author.Books</c> 逐项映射为 <c>AuthorBookDto</c>。
    /// </remarks>
    public ICollection<AuthorBookDto> Books { get; init; } = [];
}
