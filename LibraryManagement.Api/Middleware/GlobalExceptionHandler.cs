using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagement.Api.Middleware;

/// <summary>
/// 全局未处理异常处理器：记录错误日志，并以统一的 500 <see cref="ProblemDetails"/> 响应替代异常堆栈。
/// </summary>
/// <remarks>
/// 在 <c>Program.cs</c> 中通过 <c>AddExceptionHandler&lt;GlobalExceptionHandler&gt;()</c> 注册，
/// 并由管道最外层的 <c>UseExceptionHandler()</c> 在路由、控制器、Minimal API 端点或服务抛出未处理异常时调用。
/// 对其他中间件主动返回的错误（如 <c>ErrorOr</c> 映射的 4xx）不经过这里，只有真正未处理的异常才会被转换。
/// 返回值 <c>true</c> 表示异常已处理，异常不再向服务器传播；正常完成后响应状态码为 500。
/// </remarks>
public class GlobalExceptionHandler : IExceptionHandler
{
    private readonly ILogger<GlobalExceptionHandler> _logger;

    /// <summary>
    /// 通过依赖注入获取日志记录器。
    /// </summary>
    /// <param name="logger">以 <see cref="GlobalExceptionHandler"/> 为类别的日志记录器。</param>
    public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// 处理未捕获的异常：记录异常详情，设置 HTTP 500，并写出一份不暴露内部实现的通用问题响应。
    /// </summary>
    /// <param name="httpContext">当前请求的 HTTP 上下文，用于设置状态码和写入响应体。</param>
    /// <param name="exception">下游管道抛出的未处理异常，仅写入服务端日志，不返回给客户端。</param>
    /// <param name="cancellationToken">请求中止令牌，透传给 JSON 写出操作。</param>
    /// <returns>始终返回 <c>true</c> 的 <see cref="ValueTask{TResult}"/>，表示该异常已被完全处理。</returns>
    /// <remarks>
    /// 响应使用 <c>WriteAsJsonAsync</c> 默认的 JSON 内容类型（<c>application/json; charset=utf-8</c>），
    /// 而非 <c>application/problem+json</c>；<c>Detail</c> 固定为通用提示，避免泄露异常消息、SQL 或堆栈。
    /// 该处理器要求响应尚未开始写出；若业务已将部分响应发送给客户端，框架无法再用 500 覆盖该响应。
    /// </remarks>
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext, 
        Exception exception, 
        CancellationToken cancellationToken)
    {
        // 以 Error 级别记录完整异常（含堆栈），供运维排查；这是异常内部细节唯一可见的地方。
        _logger.LogError(exception, "An unhandled exception has occurred.");
        // 先设置状态码，再写出响应体。
        httpContext.Response.StatusCode = StatusCodes.Status500InternalServerError;

        // 写出一份固定文案的 ProblemDetails，不包含 exception.Message，防止内部信息泄露给调用方。
        await httpContext.Response.WriteAsJsonAsync(
            new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "Internal Server Error",
                Detail = "An unhandled exception has occurred. Please try again later."
            },
            cancellationToken);

        // 告知异常处理中间件无需继续传播或二次写出响应。
        return true;
    }
}
