using Microsoft.AspNetCore.Mvc.Filters;

namespace LibraryManagement.Api.Filters;

/// <summary>
/// MVC 动作过滤器，在控制器动作执行前、后各写入一条结构化信息日志，便于追踪调用与结果状态。
/// </summary>
/// <remarks>
/// 在 <c>Program.cs</c> 中以 scoped 生命周期注册，并由作者控制器的
/// <c>[ServiceFilter(typeof(LogActionFilter))]</c> 特性按类型解析应用（包括允许匿名的查询动作）。
/// 它只观察请求，不修改参数、返回值，也不吞掉异常；日志通过 <see cref="ILogger{TCategoryName}"/> 输出。
/// </remarks>
public class LogActionFilter : IActionFilter
{
    private readonly ILogger<LogActionFilter> _logger;

    /// <summary>
    /// 通过依赖注入获取日志记录器。
    /// </summary>
    /// <param name="logger">以 <see cref="LogActionFilter"/> 为日志类别的记录器，由容器按 scoped 生命周期提供。</param>
    public LogActionFilter(ILogger<LogActionFilter> logger)
    {
        _logger = logger;
    }

    /// <summary>
    /// 在动作方法执行之前记录动作显示名及所有已绑定的动作参数。
    /// </summary>
    /// <param name="context">动作执行上下文，包含动作描述符、路由/查询参数及模型绑定后的动作参数。</param>
    /// <remarks>
    /// 此阶段位于授权过滤器与模型绑定之后、动作方法调用之前。日志以结构化占位符记录参数名与参数值，
    /// 参数值按其 <c>ToString()</c> 结果输出（多数集合只显示类型名），因此这里只适合记录少量简单参数；
    /// 若动作包含敏感参数，应避免把该过滤器挂到对应控制器上。
    /// 过滤器不调用 <c>context.Result</c>，不会短路动作执行。
    /// </remarks>
    public void OnActionExecuting(ActionExecutingContext context)
    {
        var actionName = context.ActionDescriptor.DisplayName;
        _logger.LogInformation("Executing action: {ActionName}", actionName);

        // 遍历模型绑定得到的动作参数：键为参数名，值为绑定后的对象。
        foreach(var argument in context.ActionArguments)
        {
            _logger.LogInformation(
                " Argument: {Name} = {Value}", argument.Key, argument.Value);
        }
    }

    /// <summary>
    /// 在动作方法返回（或抛出异常）之后、结果执行之前记录动作显示名与当前响应状态码。
    /// </summary>
    /// <param name="context">动作已执行上下文，可用于读取动作描述符、异常信息与当前 HTTP 响应。</param>
    /// <remarks>
    /// 动作返回值对应的状态码通常在 MVC 执行结果（result execution）时才写入响应，因此此时读取的
    /// <c>HttpContext.Response.StatusCode</c> 可能仍是默认的 200，而非最终写出的 201/400/404 等；
    /// 若动作抛出异常，异常也尚未被外层异常处理中间件转换为 500。定位问题时请结合响应日志判断。
    /// </remarks>
    public void OnActionExecuted(ActionExecutedContext context)
    {
        var actionName = context.ActionDescriptor.DisplayName;
        // 此时结果尚未执行，响应状态码可能还是默认值 200，仅供参考。
        var statusCode = context.HttpContext.Response.StatusCode;

        _logger.LogInformation("Executed action: {ActionName}, Status: {StatusCode}",
            actionName, statusCode);
    }
}
