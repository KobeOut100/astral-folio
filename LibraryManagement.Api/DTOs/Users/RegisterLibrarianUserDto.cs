using System.ComponentModel.DataAnnotations;

namespace LibraryManagement.Api.DTOs.Users;

/// <summary>
/// 注册图书管理员账户的请求体 DTO，对应 <c>register-librarian</c> 接口接收的 JSON 数据。
/// </summary>
/// <remarks>
/// 控制器带有 <c>[ApiController]</c>，自动执行 DataAnnotations 验证，失败时返回 400；无 FluentValidation 验证器。
/// 该端点要求调用者已认证且具有 <c>Librarian</c> 角色。服务层只创建 Identity 用户并尝试分配 <c>Librarian</c> 角色，
/// 不创建会员档案；邮箱重复或密码不符合 Identity 策略时返回 400。
/// </remarks>
public record RegisterLibrarianUserDto
{
    // 邮箱同时作为 Identity 的 UserName 使用，重复用户名或密码策略失败由服务层转为 400。
    /// <summary>
    /// 新管理员账户的邮箱，必填且必须符合邮箱地址格式。
    /// </summary>
    /// <remarks>
    /// 通过 JSON 请求体绑定，由 <c>[Required]</c> 与 <c>[EmailAddress]</c> 校验，未标注最大长度。
    /// 服务层把它同时写入 Identity 用户的 <c>Email</c> 和 <c>UserName</c>，创建用户失败时返回 400。
    /// </remarks>
    [Required]
    [EmailAddress]
    public required string Email { get; init; }

    /// <summary>
    /// 新管理员账户的密码，必填。
    /// </summary>
    /// <remarks>
    /// 通过 JSON 请求体绑定，仅由 <c>[Required]</c> 校验非空，没有在此处声明长度或复杂度规则。
    /// 密码策略由服务层的 Identity <c>UserManager.CreateAsync</c> 检查，校验通过后保存密码哈希。
    /// </remarks>
    [Required]
    public required string Password { get; init; }
}