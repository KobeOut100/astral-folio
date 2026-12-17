namespace LibraryManagement.Api.RequestParameters.Enums;

/// <summary>
/// 查询结果排序方向枚举，通过查询参数 <c>sortDirection</c> 绑定，默认为升序。
/// </summary>
/// <remarks>
/// 成员未显式赋值，按声明顺序隐式为 <c>Asc</c> = 0、<c>Desc</c> = 1。
/// 排序扩展通过判断方向是否等于 <c>Asc</c> 选择 <c>OrderBy</c> 或 <c>OrderByDescending</c>。
/// </remarks>
public enum SortDirection
{
    /// <summary>
    /// 升序排列，是查询参数的默认方向（隐式枚举值为 0）。
    /// </summary>
    Asc, 

    /// <summary>
    /// 降序排列（隐式枚举值为 1）。
    /// </summary>
    Desc
}
