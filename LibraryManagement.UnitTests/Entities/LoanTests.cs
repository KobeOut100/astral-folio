using LibraryManagement.Api.Entities;

namespace LibraryManagement.UnitTests.Entities;

/// <summary>
/// 验证 <c>Loan.Status</c> 的派生状态规则：已归还优先返回 <c>Returned</c>；
/// 未归还时仅当到期日早于本地今天才判为 <c>Overdue</c>，到期日为今天或未来均为 <c>Active</c>。
/// </summary>
[TestFixture]
internal class LoanTests
{
    // 与被测 Loan.Status 内部使用的本地日期基准保持一致，避免固定日期随运行时间推移而越过“今天”边界。
    private static readonly DateOnly Today = DateOnly.FromDateTime(DateTime.Today);

    /// <summary>
    /// 借阅未归还且到期日位于明天时，借阅仍处于借期内，应判定为 <c>Active</c>。
    /// </summary>
    [Test]
    public void Status_ShouldBeActive_WhenNotReturnedAndDueDateIsInTheFuture()
    {
        var cut = CreateLoan(dueDate: Today.AddDays(1));

        Assert.That(cut.Status, Is.EqualTo(LoanStatus.Active));
    }

    /// <summary>
    /// 借阅未归还且到期日就是今天时，由于逾期判断只比较到期日是否早于今天，
    /// 到期日当天仍应判定为 <c>Active</c>，不能提前算作逾期。
    /// </summary>
    [Test]
    public void Status_ShouldBeActive_WhenNotReturnedAndDueDateIsToday()
    {
        // 覆盖日期相等边界：到期日当天尚未过期，仍属于 Active。
        var cut = CreateLoan(dueDate: Today);

        Assert.That(cut.Status, Is.EqualTo(LoanStatus.Active));
    }

    /// <summary>
    /// 借阅未归还且到期日为昨天时，到期日已早于今天，应判定为 <c>Overdue</c>。
    /// </summary>
    [Test]
    public void Status_ShouldBeOverdue_WhenNotReturnedAndDueDateHasPassed()
    {
        var cut = CreateLoan(dueDate: Today.AddDays(-1));

        Assert.That(cut.Status, Is.EqualTo(LoanStatus.Overdue));
    }

    /// <summary>
    /// 借阅已在今天归还，且到期日在未来时，应判定为 <c>Returned</c>。
    /// </summary>
    [Test]
    public void Status_ShouldBeReturned_WhenReturnedBeforeDueDate()
    {
        var cut = CreateLoan(dueDate: Today.AddDays(7), returnDate: Today);

        Assert.That(cut.Status, Is.EqualTo(LoanStatus.Returned));
    }

    /// <summary>
    /// 借阅已归还但到期日早已过去时，<c>ReturnDate</c> 的优先级高于逾期判断，
    /// 因此仍应判定为 <c>Returned</c> 而不是 <c>Overdue</c>。
    /// </summary>
    [Test]
    public void Status_ShouldBeReturned_WhenReturnedAndDueDateHasPassed()
    {
        // 即便按日期已逾期，只要存在归还日期，状态就应优先归类为 Returned。
        var cut = CreateLoan(dueDate: Today.AddDays(-7), returnDate: Today);

        Assert.That(cut.Status, Is.EqualTo(LoanStatus.Returned));
    }

    /// <summary>
    /// 构造状态判断所需的最小 <c>Loan</c> 实体：固定关联的图书与会员，并让借阅日期早于到期日。
    /// </summary>
    /// <param name="dueDate">借阅到期日，决定未归还时的状态边界。</param>
    /// <param name="returnDate">归还日期；为 <c>null</c> 表示尚未归还。</param>
    /// <returns>只填充必填字段与到期、归还日期的借阅实体。</returns>
    private static Loan CreateLoan(DateOnly dueDate, DateOnly? returnDate = null)
    {
        // BookId、MemberId 与 LoanDate 是实体的 required 字段，填入固定值满足构造要求；Status 只依赖 DueDate 与 ReturnDate。
        return new Loan
        {
            BookId = 1,
            MemberId = 1,
            LoanDate = dueDate.AddDays(-14),
            DueDate = dueDate,
            ReturnDate = returnDate
        };
    }
}
