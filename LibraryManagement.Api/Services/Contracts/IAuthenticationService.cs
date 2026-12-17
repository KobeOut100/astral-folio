using ErrorOr;
using LibraryManagement.Api.DTOs.Members;
using LibraryManagement.Api.DTOs.Users;

namespace LibraryManagement.Api.Services.Contracts;

/// <summary>
/// 认证服务契约：负责会员与图书管理员账户注册、会员档案创建以及登录签发 JWT。
/// </summary>
public interface IAuthenticationService
{
    /// <summary>
    /// 注册会员账户：创建 Identity 用户并分配 Member 角色，同时创建与其关联且处于启用状态的会员档案。
    /// </summary>
    /// <param name="registerDto">会员注册信息，包含姓名、邮箱和密码。</param>
    /// <returns>
    /// 成功时返回新建会员的 <see cref="ReadMemberDto"/>；
    /// Identity 创建用户失败（如邮箱重复、密码不符合策略）时返回 Validation 类型的错误。
    /// </returns>
    /// <remarks>
    /// 用户创建与会员档案写入应作为一个整体完成，失败时不应留下孤立的用户或会员记录；
    /// 该契约只会创建 Member 角色的账户，不会创建图书管理员。
    /// </remarks>
    Task<ErrorOr<ReadMemberDto>> RegisterMemberAsync(
        RegisterMemberUserDto registerDto);

    /// <summary>
    /// 注册图书管理员账户并为其分配 Librarian 角色。
    /// </summary>
    /// <param name="registerDto">图书管理员的邮箱和密码。</param>
    /// <returns>
    /// 成功时返回 <see cref="Created"/>；Identity 创建用户失败时返回 Validation 类型的错误。
    /// </returns>
    /// <remarks>
    /// 仅创建 Identity 用户与角色，不创建会员档案。
    /// 本契约不涉及调用者权限，对应的 HTTP 端点通过授权策略限制为仅 Librarian 角色可调用。
    /// </remarks>
    Task<ErrorOr<Created>> RegisterLibrarianAsync(
        RegisterLibrarianUserDto registerDto);

    /// <summary>
    /// 校验登录邮箱和密码，成功后签发 JWT 访问令牌。
    /// </summary>
    /// <param name="loginDto">登录凭据，包含邮箱和明文密码。</param>
    /// <returns>
    /// 成功时返回 JWT 字符串（不含 Bearer 前缀）；
    /// 邮箱不存在或密码不匹配时统一返回 Unauthorized 类型的 InvalidCredentials 错误。
    /// </returns>
    /// <remarks>
    /// 令牌的签名密钥、颁发者、受众和过期时间由 JwtSettings 配置决定，
    /// 载荷包含用户 Id、邮箱和角色声明供后续请求鉴权使用。
    /// </remarks>
    Task<ErrorOr<string>> LoginAsync(LoginDto loginDto);
}
