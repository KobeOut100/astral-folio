using FluentValidation;

namespace LibraryManagement.Api.Filters;

/// <summary>
/// Minimal API 端点过滤器，对当前端点绑定参数中类型为 <typeparamref name="T"/> 的 DTO 执行 FluentValidation 验证。
/// </summary>
/// <typeparam name="T">待验证的请求 DTO 类型，必须为引用类型；对应的 <see cref="IValidator{T}"/> 需已注册到依赖注入容器。</typeparam>
/// <remarks>
/// 端点通过 <c>AddEndpointFilter&lt;ValidationFilter&lt;CreateCategoryDto&gt;&gt;()</c> 等形式将其挂在
/// 分类新增/更新与会员更新端点上。端点在参数绑定完成后、处理委托执行前调用 <see cref="InvokeAsync"/>：
/// 验证失败时直接返回 400 的 <see cref="HttpValidationProblemDetails"/> 并短路后续管道，成功时才继续执行端点。
/// </remarks>
public class ValidationFilter<T> : IEndpointFilter where T : class
{
    /// <summary>
    /// 从当前请求的已绑定参数中取出 <typeparamref name="T"/>，验证通过则调用下一个管道，否则返回验证问题响应。
    /// </summary>
    /// <param name="context">端点过滤器调用上下文，包含绑定后的参数集合与请求服务容器。</param>
    /// <param name="next">端点过滤器管道中的下一个委托（通常是端点处理逻辑）。</param>
    /// <returns>
    /// 验证失败时为 <c>Results.ValidationProblem</c> 产生的 400 响应对象；验证成功时为 <paramref name="next"/> 的返回值。
    /// </returns>
    /// <remarks>
    /// 依赖 JSON 请求体绑定已提供非空 DTO（若缺少合法请求体，模型绑定会在过滤器之前返回 400）；
    /// 验证器按 scoped 生命周期从 <c>HttpContext.RequestServices</c> 解析，因此可在同一次请求内复用。
    /// 只验证参数列表中第一个可赋值为 <typeparamref name="T"/> 的参数，其余参数不参与校验。
    /// 验证失败时不会调用 <paramref name="next"/>，因此端点不会读写数据库。
    /// </remarks>
    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context, 
        EndpointFilterDelegate next)
    {
        // 从端点绑定好的参数中找出目标 DTO；不假设它固定在某个参数下标。
        var dto = context.Arguments.OfType<T>().FirstOrDefault();
        // 按泛型类型从请求级容器解析对应的验证器；若未注册，GetRequiredService 会抛出异常。
        var validator = context.HttpContext.RequestServices
            .GetRequiredService<IValidator<T>>();

        // 异步执行全部规则（FluentValidation 默认继续执行同一属性的后续规则），dto! 表示信任模型绑定已保证非空。
        var validationResult = await validator.ValidateAsync(dto!);
        if (!validationResult.IsValid)
        {
            // 将错误按属性名聚合为 Errors 字典，返回 400 验证问题响应并短路，不进入端点处理委托。
            return Results.ValidationProblem(validationResult.ToDictionary());
        }

        // 校验通过：继续执行端点过滤器管道及最终的处理方法。
        return await next(context);
    }
}
