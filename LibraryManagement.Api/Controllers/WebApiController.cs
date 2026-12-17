using ErrorOr;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagement.Api.Controllers;

/// <summary>
/// Web API 控制器基类，继承自 <see cref="ControllerBase"/>，集中提供服务层错误到 HTTP 问题响应的转换。
/// </summary>
/// <remarks>
/// 派生控制器通过 <see cref="ErrorOr.Error"/> 承载业务结果，并调用 <see cref="Problem(Error)"/> 将错误统一转换为 ProblemDetails；
/// 这样控制器无需在各 action 中重复编写状态码判断，同时保持控制器风格的响应格式一致。
/// </remarks>
public class WebApiController : ControllerBase
{
    /// <summary>
    /// 将服务层返回的 <see cref="Error"/> 转换为带对应 HTTP 状态码的 ProblemDetails 响应。
    /// </summary>
    /// <param name="error">服务层返回的错误对象，包含错误类型与错误描述。</param>
    /// <returns>一个包含 ProblemDetails 的 action 结果，其状态码由错误类型决定。</returns>
    /// <remarks>
    /// 状态码映射规则：Validation 映射为 400 Bad Request，NotFound 映射为 404 Not Found，
    /// Conflict 映射为 409 Conflict，Unauthorized 映射为 401 Unauthorized，Forbidden 映射为 403 Forbidden，
    /// Failure、Unexpected 以及其他未知错误类型统一映射为 500 Internal Server Error。
    /// 响应体的 detail 使用 <see cref="Error.Description"/>，不包含 ErrorOr 的错误码。
    /// </remarks>
    protected ActionResult Problem(Error error)
    {
        var type = error.Type;

        // 将 ErrorOr 的抽象错误类型转换为 HTTP 状态码；未识别的类型按服务器内部错误处理。
        var statusCode = error.Type switch
        {
            ErrorType.Validation => StatusCodes.Status400BadRequest,
            ErrorType.NotFound => StatusCodes.Status404NotFound,
            ErrorType.Conflict => StatusCodes.Status409Conflict,
            ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            ErrorType.Failure => StatusCodes.Status500InternalServerError,
            ErrorType.Unexpected => StatusCodes.Status500InternalServerError,
            _ => StatusCodes.Status500InternalServerError
        };

        // 调用基类 ControllerBase.Problem(detail, statusCode) 构造 ProblemDetails，避免与当前接收 Error 的重载混淆。
        return Problem(
            detail: error.Description,
            statusCode: statusCode);
    }
}
