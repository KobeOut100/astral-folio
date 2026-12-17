namespace LibraryManagement.Api.DTOs.Authors;

/// <summary>
/// 作者列表项响应 DTO，仅包含作者的基本字段而不包含关联图书。
/// </summary>
/// <remarks>
/// 仅用于响应输出，不参与请求验证；<c>required</c> 约束映射生成代码必须赋值。
/// </remarks>
public record ReadAuthorDto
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
}
