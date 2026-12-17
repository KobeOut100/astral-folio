using LibraryManagement.Api.RequestParameters.Enums;
using Microsoft.AspNetCore.Mvc;

namespace LibraryManagement.Api.RequestParameters;

// 泛型参数约束为 struct, Enum，确保 TSortBy? 是 Nullable<TSortBy> 且排序字段只能在预定义枚举成员中选择。
/// <summary>
/// 通用的查询字符串排序参数，包含可选排序字段和排序方向。
/// </summary>
/// <typeparam name="TSortBy">排序字段枚举类型，必须是值类型枚举，实际使用 <c>BookSortBy</c> 或 <c>LoanSortBy</c>。</typeparam>
/// <remarks>
/// 两个属性均通过 <c>[FromQuery]</c> 从查询字符串绑定，没有 DataAnnotations 或 FluentValidation 校验。
/// 未提供 <c>sortBy</c> 时 <c>SortBy</c> 为 <c>null</c>，分页查询扩展会回退为按实体主键升序；
/// 未提供 <c>sortDirection</c> 时默认为 <c>SortDirection.Asc</c>。查询字符串中的枚举无法解析时由
/// <c>[ApiController]</c> 模型验证返回 400。排序字段是封闭枚举，查询扩展以 switch 白名单映射到固定属性表达式，
/// 不接收任意字段名或排序表达式，因此不存在拼接用户输入进行排序的风险。
/// </remarks>
public record SortingParameters<TSortBy> where TSortBy : struct, Enum
{
    /// <summary>
    /// 主排序字段，对应查询参数 <c>sortBy</c>；未提供时为 <c>null</c>。
    /// </summary>
    /// <remarks>
    /// getter 返回枚举值；值为 <c>null</c> 时查询扩展按实体主键 Id 升序排序。若模型绑定接受了未定义的枚举数值，
    /// 查询扩展的 switch 会落入默认分支，同样回退到 Id 升序。
    /// </remarks>
    [FromQuery(Name = "sortBy")]
    public TSortBy? SortBy { get; init; } = null;

    /// <summary>
    /// 排序方向，对应查询参数 <c>sortDirection</c>；未提供时默认为升序 <c>SortDirection.Asc</c>。
    /// </summary>
    /// <remarks>
    /// 仅在识别到具体 <c>SortBy</c> 时生效：扩展方法比较该值是否等于 <c>SortDirection.Asc</c>，等于时使用升序，
    /// 其余值使用降序；回退到 Id 升序的默认分支不受此方向影响。该属性没有额外校验特性。
    /// </remarks>
    [FromQuery(Name = "sortDirection")]
    public SortDirection SortDirection { get; init; } = SortDirection.Asc;
}
