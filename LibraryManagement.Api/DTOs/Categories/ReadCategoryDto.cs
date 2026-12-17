namespace LibraryManagement.Api.DTOs.Categories;

/// <summary>
/// 分类响应 DTO，用于表示分类列表或单个分类的主键与名称。
/// </summary>
/// <remarks>
/// 仅用于响应输出，不参与请求校验；<c>required</c> 要求映射生成代码设置所有属性。
/// </remarks>
public record ReadCategoryDto
{
    /// <summary>
    /// 分类主键。
    /// </summary>
    public required int Id { get; init; }

    /// <summary>
    /// 分类名称。
    /// </summary>
    public required string Name { get; init; }
}