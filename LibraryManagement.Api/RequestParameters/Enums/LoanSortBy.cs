namespace LibraryManagement.Api.RequestParameters.Enums;

/// <summary>
/// 借阅记录列表查询支持的排序字段白名单，通过查询参数 <c>sortBy</c> 绑定。
/// </summary>
/// <remarks>
/// 成员未显式赋值，按声明顺序隐式取值 0、1。排序扩展用 switch 将每个成员映射到固定的日期属性表达式，
/// 未指定或未定义的值回退为按借阅记录 Id 升序；所有成功排序最后都会追加借阅记录 Id 升序作为稳定次序键。
/// 借阅状态是实时计算属性，不属于此排序枚举。
/// </remarks>
public enum LoanSortBy
{
    /// <summary>
    /// 按借出日期 <c>Loan.LoanDate</c> 排序，方向由 <c>SortDirection</c> 决定。
    /// </summary>
    LoanDate,

    /// <summary>
    /// 按应归还日期 <c>Loan.DueDate</c> 排序，方向由 <c>SortDirection</c> 决定。
    /// </summary>
    DueDate
}

