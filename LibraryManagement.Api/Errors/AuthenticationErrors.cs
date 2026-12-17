using ErrorOr;

namespace LibraryManagement.Api.Errors;

/// <summary>
/// 认证相关的 ErrorOr 错误工厂。
/// </summary>
/// <remarks>
/// 这些错误由 <c>AuthenticationService</c> 通过 <c>ErrorOr&lt;T&gt;</c> 返回，
/// 控制器继承的 <c>WebApiController.Problem(Error)</c> 按下述 <c>ErrorType</c> 映射 HTTP 状态码：
/// Validation → 400 Bad Request，Unauthorized → 401 Unauthorized。
/// </remarks>
public static class AuthenticationErrors
{
    /// <summary>
    /// 注册失败：Identity 创建用户时未通过（如邮箱已被占用、密码不满足复杂度要求）。
    /// </summary>
    /// <param name="description">Identity 返回的首条错误描述，原样作为 ProblemDetails 的 detail。</param>
    /// <returns>类型为 <c>Validation</c> 的错误，经控制器映射为 HTTP 400。</returns>
    public static Error RegistrationFailed(string description) =>
        Error.Validation(description: description);

    /// <summary>
    /// 登录凭据无效：邮箱不存在或密码不匹配时统一返回该错误，避免向调用方泄露账号是否存在。
    /// </summary>
    /// <returns>类型为 <c>Unauthorized</c> 的错误，经控制器映射为 HTTP 401。</returns>
    public static Error InvalidCredentials() =>
        Error.Unauthorized(description: "The email or password is incorrect.");
}
