using System.ComponentModel.DataAnnotations;

namespace LibraryManagement.Api.DTOs.Users;

/// <summary>
/// 登录请求体 DTO，携带邮箱和明文密码以换取 JWT 访问令牌。
/// </summary>
/// <remarks>
/// 对应登录接口的 JSON 请求体。控制器带有 <c>[ApiController]</c>，自动执行 DataAnnotations 校验，
/// 邮箱格式不合法或缺少必填字段时返回 400；该 DTO 没有 FluentValidation 验证器。
/// 邮箱不存在或密码不匹配由认证服务统一返回 401，不区分具体失败原因。
/// </remarks>
public record LoginDto
{
    // [EmailAddress] 只校验邮箱格式；账户是否存在与密码是否匹配由 AuthenticationService 统一校验并返回 401。
    /// <summary>
    /// 登录邮箱，必填且必须符合邮箱地址格式。
    /// </summary>
    /// <remarks>
    /// 通过 JSON 请求体绑定，由 <c>[Required]</c> 和 <c>[EmailAddress]</c> 校验；未标注最大长度。
    /// 服务层通过 Identity 的用户管理器按邮箱查找用户，登录失败与密码错误复用同一凭据错误。
    /// </remarks>
    [Required]
    [EmailAddress]
    public required string Email { get; init; }

    /// <summary>
    /// 登录密码（明文），必填。
    /// </summary>
    /// <remarks>
    /// 通过 JSON 请求体绑定，仅由 <c>[Required]</c> 校验非空；未在此处限制最小长度或字符复杂度。
    /// 服务层使用 <c>UserManager.CheckPasswordAsync</c> 与存储的密码哈希比对，不匹配时返回 401。
    /// </remarks>
    [Required]
    public required string Password { get; init; }
}
