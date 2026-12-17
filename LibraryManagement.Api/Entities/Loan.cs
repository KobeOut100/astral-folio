namespace LibraryManagement.Api.Entities;

/// <summary>
/// 借阅记录实体：记录哪本书被哪位会员借出、借出/应还/实际归还日期，并实时计算借阅状态。
/// </summary>
public class Loan
{
    /// <summary>借阅记录主键，由数据库自增生成。</summary>
    public int Id { get; set; }

    /// <summary>被借图书的外键（必填、已建索引）；数据库约定为级联删除，但服务删除图书前会拦截存在借阅记录的情况。</summary>
    public required int BookId { get; set; }

    /// <summary>被借图书导航属性；未 Include 加载或未显式赋值时可能为 null。</summary>
    public Book? Book { get; set; }

    /// <summary>借阅会员的外键（必填、已建索引），与 <see cref="Member"/>.Loans 构成一对多关系。</summary>
    public required int MemberId { get; set; }

    /// <summary>借阅会员导航属性；未 Include 加载或未显式赋值时可能为 null。</summary>
    public Member? Member { get; set; }

    /// <summary>借出日期（日期部分，无时间与时区信息），不能晚于 <see cref="DueDate"/>。</summary>
    public required DateOnly LoanDate { get; set; }

    /// <summary>应归还日期；与借出日期同日也被允许，未归还且早于今天时视为逾期。</summary>
    public required DateOnly DueDate { get; set; }

    /// <summary>实际归还日期；为 null 表示尚未归还，归还时由服务写入服务器当天的本地日期。</summary>
    public DateOnly? ReturnDate { get; set; }

    /// <summary>
    /// 根据 <see cref="ReturnDate"/> 与 <see cref="DueDate"/> 实时推导的借阅状态（不持久化到数据库）。
    /// </summary>
    /// <remarks>
    /// 判定优先级：只要已归还即为 Returned（即使已超过应还日期）；未归还且 DueDate 早于服务器本地当天为 Overdue；
    /// 其余情况（含 DueDate 等于今天）为 Active。该属性没有 setter，表中不存储对应列；
    /// 按状态筛选时 <c>LoanQueryableExtensions</c> 使用等价的 SQL 条件在数据库端过滤。
    /// </remarks>
    public LoanStatus Status => ReturnDate.HasValue
        ? LoanStatus.Returned
        : DueDate < DateOnly.FromDateTime(DateTime.Today)
            ? LoanStatus.Overdue
            : LoanStatus.Active;
            
}
