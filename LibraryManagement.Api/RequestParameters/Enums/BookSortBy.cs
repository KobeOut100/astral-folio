namespace LibraryManagement.Api.RequestParameters.Enums;

/// <summary>
/// 图书列表查询支持的排序字段白名单，通过查询参数 <c>sortBy</c> 绑定。
/// </summary>
/// <remarks>
/// 成员未显式赋值，按声明顺序隐式取值 0、1。排序扩展用 switch 将每个成员映射到固定的属性表达式，
/// 未指定或未定义的值回退为按图书 Id 升序；所有成功排序最后都会追加图书 Id 升序作为稳定次序键。
/// </remarks>
public enum BookSortBy
{
    /// <summary>
    /// 按当前可借册数 <c>Book.AvailableCopies</c> 排序，方向由 <c>SortDirection</c> 决定。
    /// </summary>
    AvailableCopies,

    /// <summary>
    /// 按图书标题 <c>Book.Title</c> 排序，方向由 <c>SortDirection</c> 决定。
    /// </summary>
    Title
}

