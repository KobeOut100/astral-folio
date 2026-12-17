using System.ComponentModel.DataAnnotations;

namespace LibraryManagement.Api.DTOs.Authors;

/// <summary>
/// 作者 JSON Patch 的局部更新目标 DTO，配合 <c>JsonPatchDocument&lt;PatchAuthorDto&gt;</c> 使用。
/// </summary>
/// <remarks>
/// 请求体本身是 JSON Patch 文档而非该对象的完整 JSON。控制器先对新的空 DTO 试应用补丁并调用
/// <c>TryValidateModel</c>，以便对补丁后的属性值执行 DataAnnotations 校验，校验失败返回 400；
/// 随后服务层先把现有作者通过 <c>AuthorMapper.ToPatchDto</c> 映射成包含当前值的底稿，再应用补丁。
/// 因此未在补丁中涉及的字段保持原值。该 DTO 没有 FluentValidation 验证器。
/// </remarks>
public record PatchAuthorDto
{
    /// <summary>
    /// 要局部更新的名字（名）；可空以承接补丁底稿，非空时长度必须在 1 到 50 个字符之间。
    /// </summary>
    /// <remarks>
    /// 未在补丁中修改时保留当前作者的名字。<c>[MinLength(1)]</c> 拒绝空字符串，<c>[MaxLength(50)]</c> 限制最大长度；
    /// 该属性没有 <c>[Required]</c>，可空值由 PATCH 语义单独处理，并不表示要清空名字。
    /// </remarks>
    [MinLength(1)]
    [MaxLength(50)]
    public string? FirstName { get; init; }

    /// <summary>
    /// 要局部更新的姓氏；可空以承接补丁底稿，非空时长度必须在 1 到 50 个字符之间。
    /// </summary>
    /// <remarks>
    /// 未在补丁中修改时保留当前作者的姓氏。<c>[MinLength(1)]</c> 拒绝空字符串，<c>[MaxLength(50)]</c> 限制最大长度；
    /// 该属性没有 <c>[Required]</c>，可空值不表示要清空姓氏。
    /// </remarks>
    [MinLength(1)]
    [MaxLength(50)]
    public string? LastName { get; init; }

    /// <summary>
    /// 要局部更新的出生年份；可空，非空时必须在 -2000 到 2026（含边界）之间。
    /// </summary>
    /// <remarks>
    /// 底稿由当前作者映射而来，补丁未涉及该字段时保持原值；<c>[Range(-2000, 2026)]</c> 只约束非空值，
    /// <c>null</c> 能通过该特性校验。是否清空出生年份取决于 JSON Patch 操作及 Mapperly 更新映射对可空源值的处理。
    /// </remarks>
    [Range(-2000, 2026)]
    public int? YearOfBirth { get; init; }
}
