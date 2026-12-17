namespace LibraryManagement.Api.DTOs.Categories;

/// <summary>
/// 创建分类的请求体 DTO，对应分类创建端点的请求 JSON。
/// </summary>
/// <remarks>
/// 该 DTO 没有 DataAnnotations 特性，也不是 MVC 控制器动作参数，端点通过
/// <c>ValidationFilter&lt;CreateCategoryDto&gt;</c> 执行 FluentValidation 校验；校验失败返回 400。
/// <c>required</c> 要求对象构造和 JSON 反序列化时提供 <c>Name</c> 成员。
/// </remarks>
public record CreateCategoryDto
{
    /// <summary>
    /// 分类名称，必填；不能为空白字符串，最大长度 50 个字符。
    /// </summary>
    /// <remarks>
    /// 通过 JSON 请求体绑定。业务规则由 <c>CreateCategoryDtoValidator</c>（FluentValidation）中的
    /// <c>NotEmpty()</c> 与 <c>MaximumLength(50)</c> 校验；端点服务层还会检查名称是否重复，重复时返回 409。
    /// </remarks>
    public required string Name { get; init; }
}
