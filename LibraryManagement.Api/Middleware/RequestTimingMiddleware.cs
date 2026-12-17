using System.Diagnostics;

namespace LibraryManagement.Api.Middleware;

/// <summary>
/// 请求计时中间件：测量当前请求流经下游管道的耗时，并在响应头 <c>X-Response-Time-Ms</c> 中以毫秒返回。
/// </summary>
/// <remarks>
/// 采用 ASP.NET Core 的约定式中间件激活方式，在 <c>Program.cs</c> 中通过 <c>UseMiddleware&lt;RequestTimingMiddleware&gt;()</c>
/// 注册在认证、授权之后且位于端点执行之前。计时依赖 <see cref="HttpResponse.OnStarting(Func{Task})"/>：
/// 回调在响应头即将发送到客户端前执行，此时停止秒表并写入响应头，保证该头随响应一起发出。
/// 被更靠前的中间件短路或重定向的请求（如认证失败返回 401、授权失败返回 403、HTTPS 重定向）不会经过本中间件，
/// 因而不会带有该响应头。
/// </remarks>
public class RequestTimingMiddleware
{
    private readonly RequestDelegate _next;

    /// <summary>
    /// 创建请求计时中间件并保存管道中的下一个委托。
    /// </summary>
    /// <param name="next">管道中的下一个请求处理委托，由框架在构造中间件时注入。</param>
    public RequestTimingMiddleware(RequestDelegate next)
    {
        _next = next;   
    }

    /// <summary>
    /// 启动计时、注册响应头写入回调，然后调用下游管道；不捕获或转换下游抛出的异常。
    /// </summary>
    /// <param name="context">当前请求的 HTTP 上下文。</param>
    /// <returns>表示下游管道异步执行完成的任务。</returns>
    /// <remarks>
    /// 计时从进入本中间件开始，到首次准备发送响应头为止，包含下游中间件与端点生成响应的处理时间
    /// （通常不含大响应体传输到客户端的网络时间）。响应头值为 <see cref="Stopwatch.ElapsedMilliseconds"/> 的整数毫秒字符串。
    /// </remarks>
    public async Task InvokeAsync(HttpContext context)
    {
        // 在进入下游管道前开始计时。
        var stopwatch = Stopwatch.StartNew();
        // 在响应开始发送前触发的回调：此时响应头尚未真正写出，可以安全地追加 X-Response-Time-Ms。
        context.Response.OnStarting(() =>
        {
            stopwatch.Stop();
            // 头名直接写成字符串，未复用 ResponseHeaders 中的常量（该类只定义了分页相关响应头）。
            context.Response.Headers["X-Response-Time-Ms"] = stopwatch.ElapsedMilliseconds.ToString();
            return Task.CompletedTask;
        });

        // 继续执行下游管道；计时在回调触发前持续运行。
        await _next(context);
    }
}
