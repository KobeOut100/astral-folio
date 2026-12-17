using System.ComponentModel.DataAnnotations;

namespace LibraryManagement.Api.DTOs.Users;

/// <summary>
/// 注册会员账户的请求体 DTO，对应会员注册接口接收的 JSON 数据。
/// </summary>
/// <remarks>
/// 控制器带有 <c>[ApiController]</c>，自动执行 DataAnnotations 验证，失败时返回 400；无 FluentValidation 验证器。
/// 服务层在同一显式事务中创建 Identity 用户、尝试分配 <c>Member</c> 角色并创建启用状态的会员档案；
/// 邮箱重复或密码不符合 Identity 策略时返回 400。姓名字段会复制到新建的会员档案。
/// </remarks>
public record RegisterMemberUserDto
{
    /// <summary>
    /// 会员的名字（名），必填且不能为空白字符串，最大长度 50 个字符。
    /// </summary>
    /// <remarks>
    /// 通过 JSON 请求体绑定，由 <c>[Required]</c> 与 <c>[MaxLength(50)]</c> 校验；注册成功后映射到
    /// <c>Member.FirstName</c>。
    /// </remarks>
    [Required]
    [MaxLength(50)]
    public required string FirstName { get; init; }

    /// <summary>
    /// 会员的姓氏，必填且不能为空白字符串，最大长度 50 个字符。
    /// </summary>
    /// <remarks>
    /// 通过 JSON 请求体绑定，由 <c>[Required]</c> 与 <c>[MaxLength(50)]</c> 校验；注册成功后映射到
    /// <c>Member.LastName</c>。
    /// </remarks>
    [Required]
    [MaxLength(50)]
    public required string LastName { get; init; }

    // 邮箱同时作为 Identity 的 UserName 使用，重复用户名或密码策略失败由服务层转为 400。
    /// <summary>
    /// 注册登录邮箱，必填且必须符合邮箱地址格式。
    /// </summary>
    /// <remarks>
    /// 通过 JSON 请求体绑定，由 <c>[Required]</c> 与 <c>[EmailAddress]</c> 校验，未标注最大长度。
    /// 服务层将邮箱同时作为 Identity 用户的 <c>Email</c> 和 <c>UserName</c>，创建失败时返回 400。
    /// </remarks>
    [Required]
    [EmailAddress]
    public required string Email { get; init; }

    /// <summary>
    /// 会员账户的登录密码，必填。
    /// </summary>
    /// <remarks>
    /// 通过 JSON 请求体绑定，仅由 <c>[Required]</c> 校验非空，没有在此处声明长度或复杂度规则。
    /// 密码策略由服务层的 Identity <c>UserManager.CreateAsync</c> 检查，通过后保存密码哈希。
    /// </remarks>
    [Required]
    public required string Password { get; init; }
}
