namespace LibraryManagement.Api.Entities;

/// <summary>
/// 借阅状态枚举，由 <see cref="Loan.Status"/> 实时计算，也用于借阅列表的状态筛选与读模型 DTO。
/// </summary>
/// <remarks>
/// 未显式指定数值，按声明顺序隐式为 0、1、2；该枚举不存入数据库列。
/// </remarks>
public enum LoanStatus
{
    /// <summary>借阅中：尚未归还，且应还日期大于等于服务器当天（值 0）。</summary>
    Active,

    /// <summary>已归还：ReturnDate 有值，优先级最高（值 1）。</summary>
    Returned,

    /// <summary>已逾期：尚未归还，且应还日期早于服务器当天（值 2）。</summary>
    Overdue
}