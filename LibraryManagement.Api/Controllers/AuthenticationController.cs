using LibraryManagement.Api.DTOs.Members;
using LibraryManagement.Api.DTOs.Users;
using LibraryManagement.Api.Entities;
using LibraryManagement.Api.Services.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagement.Api.Controllers;

/// <summary>
/// 认证控制器：提供会员注册、图书管理员注册和登录获取 JWT 的 HTTP 接口。
/// </summary>
/// <param name="authenticationService">认证服务，负责创建 Identity 用户与角色、创建关联会员档案，以及校验登录凭据并签发 JWT。</param>
/// <remarks>
/// 路由前缀为 api/authentication。采用 Controller 风格：通过构造函数注入 <see cref="IAuthenticationService"/>，
/// 根据 <see cref="ErrorOr.Error"/> 调用基类 <see cref="WebApiController"/> 的 Problem 方法转换为 ProblemDetails，
/// 成功时返回具体 HTTP 结果；请求 DTO 上的 DataAnnotations 由 [ApiController] 自动校验并返回 400。
/// 只有 register-librarian 标注了角色授权，其余端点允许匿名访问。
/// </remarks>
[ApiController]
[Route("api/authentication")]
public class AuthenticationController(
    IAuthenticationService authenticationService) : WebApiController
{
    /// <summary>
    /// 注册会员账户：创建 Identity 用户并授予 Member 角色，同时创建关联且启用的会员档案。
    /// </summary>
    /// <param name="registerDto">会员注册信息，包含姓名、邮箱和密码；DataAnnotations 校验失败时由 [ApiController] 自动返回 400。</param>
    /// <returns>
    /// 成功时返回 201 Created，响应体为新建会员的 <see cref="ReadMemberDto"/>，Location 指向 GetMemberById 路由；
    /// 出错时返回经基类映射的 ProblemDetails（例如 Identity 创建用户失败时为 400）。
    /// </returns>
    /// <remarks>
    /// 路由：POST /api/authentication/register；未标注 [Authorize]，允许匿名访问。
    /// 服务层在事务中创建 Identity 用户（UserName 与 Email 相同）和关联的 Member 档案，并将 UserId 指向新建用户。
    /// </remarks>
    [HttpPost("register")]
    [ProducesResponseType(typeof(ReadMemberDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ReadMemberDto>> Register(
        RegisterMemberUserDto registerDto)
    {
        // 注册会员端点允许匿名访问；底层服务负责创建 Identity 用户、分配 Member 角色并写入 Member 档案。
        var result = await authenticationService.RegisterMemberAsync(registerDto);

        if(result.IsError)
        {
            // Identity 注册失败会返回 Validation 类型错误，经基类 Problem 映射为 400 ProblemDetails。
            return Problem(result.FirstError);
        }

        // 通过命名路由 GetMemberById 生成 Location 响应头，路由值使用新建会员的数据库主键，响应体返回会员资料。
        return CreatedAtRoute(
            "GetMemberById",
            new { id = result.Value.Id },
            result.Value);
    }

    /// <summary>
    /// 注册图书管理员账户：创建 Identity 用户并授予 Librarian 角色，不创建对应的会员档案。
    /// </summary>
    /// <param name="registerDto">图书管理员注册信息，包含邮箱和密码；DataAnnotations 校验失败时由 [ApiController] 自动返回 400。</param>
    /// <returns>成功时返回不含响应体的 201 Created；服务层创建用户失败时返回对应 ProblemDetails（通常为 400）。</returns>
    /// <remarks>
    /// 路由：POST /api/authentication/register-librarian；受 [Authorize(Roles = Roles.Librarian)] 保护，
    /// 仅已认证且拥有 Librarian 角色的用户可以调用，未认证返回 401，角色不符返回 403。
    /// 注意：本 action 上的 201 ProducesResponseType 声明了 <see cref="ReadMemberDto"/>，但实际成功响应为空响应体且不设置 Location 头。
    /// </remarks>
    [Authorize(Roles = Roles.Librarian)]
    [HttpPost("register-librarian")]
    [ProducesResponseType(typeof(ReadMemberDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult> RegisterLibrarian(
      RegisterLibrarianUserDto registerDto)
    {
        // 仅已认证的 Librarian 可进入此方法；未通过认证或角色授权时框架会提前返回 401 或 403。
        var result = await authenticationService.RegisterLibrarianAsync(registerDto);

        if (result.IsError)
        {
            // Identity 创建用户失败（如邮箱重复或密码不合格）以 Validation 错误返回，此处转换为 400 ProblemDetails。
            return Problem(result.FirstError);
        }

        // 仅返回 201 状态码，不返回用户信息，也不设置指向新资源的 Location 头。
        return StatusCode(StatusCodes.Status201Created);
    }

    /// <summary>
    /// 校验邮箱和密码，并在认证成功后签发 JWT 访问令牌。
    /// </summary>
    /// <param name="loginDto">登录凭据，包含邮箱和密码；DataAnnotations 校验失败时由 [ApiController] 自动返回 400。</param>
    /// <returns>
    /// 成功时返回 200 OK 及 JWT 字符串（不含 Bearer 前缀）；
    /// 邮箱不存在或密码不匹配时返回 401 Unauthorized 的 ProblemDetails。
    /// </returns>
    /// <remarks>
    /// 路由：POST /api/authentication/login；未标注 [Authorize]，允许匿名访问。
    /// 服务层对邮箱不存在与密码错误使用同一个 InvalidCredentials 错误，避免向调用方泄露账户是否存在。
    /// </remarks>
    [HttpPost("login")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<string>> Login(LoginDto loginDto)
    {
        // 登录端点允许匿名访问，由服务层校验凭据并生成包含用户 Id、邮箱和角色声明的 JWT。
        var result = await authenticationService.LoginAsync(loginDto);

        if (result.IsError)
        {
            // InvalidCredentials 属于 Unauthorized 类型，经基类 Problem 映射为 401 ProblemDetails。
            return Problem(result.FirstError);
        }

        // 以 200 返回令牌字符串本身，不额外包装为对象，也不添加 Bearer 前缀。
        return Ok(result.Value);
    }
}
