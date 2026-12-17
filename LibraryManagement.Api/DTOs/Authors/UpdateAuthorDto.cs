using System.ComponentModel.DataAnnotations;

namespace LibraryManagement.Api.DTOs.Authors;

/// <summary>
/// 全量更新作者的请求体 DTO，对应 PUT 更新接口接收的 JSON 数据。
/// </summary>
/// <remarks>
/// 控制器带有 <c>[ApiController]</c>，自动执行 DataAnnotations 验证并在失败时返回 400；无 FluentValidation 验证器。
/// 更新时按全量语义覆盖可编辑字段：<c>YearOfBirth</c> 省略或为 <c>null</c> 都会把已有出生年份清空，
/// 但不会修改作者主键和已有图书关联（<c>AuthorMapper.UpdateEntity</c> 忽略这些字段）。
/// </remarks>
public record UpdateAuthorDto
{
    /// <summary>
    /// 更新后的名字（名），必填且不能为空白字符串，最大长度 50 个字符。
    /// </summary>
    /// <remarks>
    /// 由 <c>[Required]</c> 与 <c>[MaxLength(50)]</c> 校验；通过 JSON 请求体绑定并覆盖 <c>Author.FirstName</c>。
    /// </remarks>
    [Required]
    [MaxLength(50)]
    public required string FirstName { get; init; }

    /// <summary>
    /// 更新后的姓氏，必填且不能为空白字符串，最大长度 50 个字符。
    /// </summary>
    /// <remarks>
    /// 由 <c>[Required]</c> 与 <c>[MaxLength(50)]</c> 校验；通过 JSON 请求体绑定并覆盖 <c>Author.LastName</c>。
    /// </remarks>
    [Required]
    [MaxLength(50)]
    public required string LastName { get; init; }

    /// <summary>
    /// 更新后的出生年份，可选；提供时必须在 -2000 到 2026（含边界）之间。
    /// </summary>
    /// <remarks>
    /// 类型为可空整数，JSON 中省略或传 <c>null</c> 均会将 <c>Author.YearOfBirth</c> 覆盖为 <c>null</c>（清空）；
    /// 非空值由 <c>[Range(-2000, 2026)]</c> 校验。
    /// </remarks>
    [Range(-2000, 2026)]
    public int? YearOfBirth { get; init; }
}
