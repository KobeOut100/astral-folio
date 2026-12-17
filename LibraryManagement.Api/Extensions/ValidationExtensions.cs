using FluentValidation.Results;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagement.Api.Extensions;

/// <summary>
/// FluentValidation 验证结果到 HTTP Problem 响应的扩展转换方法。
/// </summary>
/// <remarks>
/// 当前端点过滤器 <c>ValidationFilter&lt;T&gt;</c> 直接使用 <c>Results.ValidationProblem</c>，
/// 尚未引用本扩展；它保留为 TypedResults 风格下把验证失败结果转换为 400 响应的辅助方法。
/// </remarks>
public static class ValidationExtensions
{
    /// <summary>
    /// 将 FluentValidation 的 <see cref="ValidationResult"/> 转换为 HTTP 400 的验证问题响应。
    /// </summary>
    /// <param name="validationResult">FluentValidation 的校验结果，通常会包含若干属性及其错误消息。</param>
    /// <returns>状态码为 400 的 <see cref="ProblemHttpResult"/>，以 <c>application/problem+json</c> 写出。</returns>
    /// <remarks>
    /// <c>validationResult.ToDictionary()</c> 按属性名聚合错误消息；<see cref="ValidationProblemDetails"/>
    /// 的 <c>Errors</c> 字典保存这些消息，<c>Status</c> 显式设为 400，并沿用默认的问题标题与类型。
    /// 本方法不检查 <c>IsValid</c>：传入有效结果会得到没有错误的 400 响应，调用方应先判断有效性。
    /// </remarks>
    public static ProblemHttpResult ToProblem(this ValidationResult validationResult)
    {
        // 通过强制类型转换把 ValidationProblemDetails 包装为 problem+json 的 TypedResults 响应。
        return TypedResults.Problem(
            new ValidationProblemDetails(validationResult.ToDictionary())
            {
                Status = StatusCodes.Status400BadRequest
            });
    }
}
