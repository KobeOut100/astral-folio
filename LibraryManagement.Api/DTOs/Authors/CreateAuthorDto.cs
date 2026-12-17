using System.ComponentModel.DataAnnotations;

namespace LibraryManagement.Api.DTOs.Authors;

/// <summary>
/// 创建作者的请求体 DTO，对应作者创建接口接收的 JSON 数据。
/// </summary>
/// <remarks>
/// 控制器带有 <c>[ApiController]</c>，会在进入服务层前自动执行 DataAnnotations 验证，验证失败返回 400；
/// 该 DTO 没有 FluentValidation 验证器。<c>required</c> 要求客户端提供成员，非空引用类型同时受模型验证约束。
/// </remarks>
public record CreateAuthorDto
{
    /// <summary>
    /// 作者的名字（名），必填且不能为空白字符串，最大长度 50 个字符。
    /// </summary>
    /// <remarks>
    /// 由 <c>[Required]</c> 与 <c>[MaxLength(50)]</c> 校验；通过 JSON 请求体绑定并映射到 <c>Author.FirstName</c>。
    /// </remarks>
    [Required]
    [MaxLength(50)]
    public required string FirstName { get; init; }

    /// <summary>
    /// 作者的姓氏，必填且不能为空白字符串，最大长度 50 个字符。
    /// </summary>
    /// <remarks>
    /// 由 <c>[Required]</c> 与 <c>[MaxLength(50)]</c> 校验；通过 JSON 请求体绑定并映射到 <c>Author.LastName</c>。
    /// </remarks>
    [Required]
    [MaxLength(50)]
    public required string LastName { get; init; }

    /// <summary>
    /// 作者的出生年份，可选；提供时必须在 -2000 到 2026（含边界）之间。
    /// </summary>
    /// <remarks>
    /// 类型为可空整数，JSON 中省略或传 <c>null</c> 均表示未知；非空值由 <c>[Range(-2000, 2026)]</c> 校验。
    /// 该值原样映射到 <c>Author.YearOfBirth</c>，不会据此计算年龄。
    /// </remarks>
    [Range(-2000, 2026)]
    public int? YearOfBirth { get; init; }
}
