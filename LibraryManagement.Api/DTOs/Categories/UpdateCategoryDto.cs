namespace LibraryManagement.Api.DTOs.Categories;

/// <summary>
/// 全量更新分类的请求体 DTO，对应分类更新端点的请求 JSON。
/// </summary>
/// <remarks>
/// 该 DTO 没有 DataAnnotations 特性，端点通过 <c>ValidationFilter&lt;UpdateCategoryDto&gt;</c> 执行
/// FluentValidation 校验；<c>required</c> 要求 JSON 中提供 <c>Name</c> 成员。更新为全量替换名称语义：
/// 新名称会覆盖原名称，但分类主键保持不变，端点服务层会检查重名并返回 409。
/// </remarks>
public record UpdateCategoryDto
{
    /// <summary>
    /// 更新后的分类名称，必填；不能为空白字符串，最大长度 50 个字符。
    /// </summary>
    /// <remarks>
    /// 通过 JSON 请求体绑定。业务规则由 <c>UpdateCategoryDtoValidator</c>（FluentValidation）中的
    /// <c>NotEmpty()</c> 与 <c>MaximumLength(50)</c> 校验；映射时仅覆盖 <c>Category.Name</c>。
    /// </remarks>
    public required string Name { get; init; }
}
