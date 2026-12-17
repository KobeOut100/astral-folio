namespace LibraryManagement.Api.DTOs.Members;

/// <summary>
/// 更新会员基本信息的请求体 DTO，对应会员更新接口接收的 JSON 数据。
/// </summary>
/// <remarks>
/// 该 DTO 没有 DataAnnotations 特性，会员更新端点通过 <c>ValidationFilter&lt;UpdateMemberDto&gt;</c> 执行
/// FluentValidation 校验。<c>required</c> 要求 JSON 中提供 <c>FirstName</c> 和 <c>LastName</c>。
/// 更新为全量覆盖姓名语义，但不会修改会员主键、启用状态、Identity 用户关联或借阅记录。
/// </remarks>
public record UpdateMemberDto
{
    /// <summary>
    /// 更新后的名字（名），必填；不能为空白字符串，最大长度 50 个字符。
    /// </summary>
    /// <remarks>
    /// 通过 JSON 请求体绑定。由 <c>UpdateMemberDtoValidator</c>（FluentValidation）的
    /// <c>NotEmpty()</c> 与 <c>MaximumLength(50)</c> 校验，失败返回 400；映射时覆盖 <c>Member.FirstName</c>。
    /// </remarks>
    public required string FirstName { get; init; }

    /// <summary>
    /// 更新后的姓氏，必填；不能为空白字符串，最大长度 50 个字符。
    /// </summary>
    /// <remarks>
    /// 通过 JSON 请求体绑定。由 <c>UpdateMemberDtoValidator</c>（FluentValidation）的
    /// <c>NotEmpty()</c> 与 <c>MaximumLength(50)</c> 校验，失败返回 400；映射时覆盖 <c>Member.LastName</c>。
    /// </remarks>
    public required string LastName { get; init; }
}
