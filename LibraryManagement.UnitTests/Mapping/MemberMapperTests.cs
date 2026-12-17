using LibraryManagement.Api.DTOs.Members;
using LibraryManagement.Api.Entities;
using LibraryManagement.Api.Mapping;

namespace LibraryManagement.UnitTests.Mapping;

/// <summary>
/// 验证 Mapperly 生成的 <c>MemberMapper</c> 对会员实体与 DTO 的映射契约：
/// 读取映射完整传递公开的 Id、姓名与激活状态；更新映射只改姓名，保留主键、激活状态与借阅导航集合。
/// </summary>
[TestFixture]
internal class MemberMapperTests
{
    private readonly MemberMapper _cut = new();
    // Member.UserId 是 required，测试中使用形如 UUID 的固定值填充该关联字段，保证实体构造完整。
    private const string SampleUserId = "bfcef2a7-a309-4345-8a69-d1234500f056";

    /// <summary>
    /// 会员的激活状态分别为 <c>true</c> 和 <c>false</c> 时，<c>ToReadDto</c> 都应映射
    /// Id、FirstName、LastName 与 IsActive 全部公开属性，并得到与源一致的 DTO。
    /// </summary>
    /// <param name="isActive">源会员的激活状态，用于覆盖布尔值两种取值。</param>
    [TestCase(true)]
    [TestCase(false)]
    public void ToReadDto_ShouldMapAllProperties(bool isActive)
    {
        var member = new Member
        {
            Id = 7,
            FirstName = "Jane",
            LastName = "Smith",
            IsActive = isActive,
            UserId = SampleUserId
        };

        var result = _cut.ToReadDto(member);

        // ReadMemberDto 仅暴露四个公开字段；完整相等比较同时验证 Id 和姓名映射，以及 IsActive 按输入透传。
        Assert.That(result, Is.EqualTo(new ReadMemberDto
        {
            Id = 7,
            FirstName = "Jane",
            LastName = "Smith",
            IsActive = isActive
        }));
    }

    /// <summary>
    /// 使用新的 FirstName 与 LastName 更新会员时，两个姓名字段应被修改，
    /// 同时保持数据库主键、激活状态以及原借阅集合不变，确保更新不会触及只读或关联字段。
    /// </summary>
    [Test]
    public void UpdateEntity_ShouldUpdateNames_AndKeepIdActiveStatusAndLoans()
    {
        var loan = new Loan
        {
            BookId = 1,
            MemberId = 7,
            LoanDate = new DateOnly(2026, 1, 1),
            DueDate = new DateOnly(2026, 1, 15)
        };
        var member = new Member
        {
            Id = 7,
            FirstName = "Jane",
            LastName = "Smith",
            IsActive = true,
            Loans = [loan],
            UserId = SampleUserId
        };
        var dto = new UpdateMemberDto { FirstName = "John", LastName = "Brown" };

        // 目标会员携带已有借阅记录和激活状态，更新后逐项核对这些非 DTO 字段是否保持原样。
        _cut.UpdateEntity(dto, member);

        Assert.That(member.FirstName, Is.EqualTo("John"));
        Assert.That(member.LastName, Is.EqualTo("Brown"));
        // UpdateEntity 忽略 Id、IsActive、Loans 与 UserId 目标，断言覆盖了其中声明的主键、状态和导航集合。
        Assert.That(member.Id, Is.EqualTo(7));
        Assert.That(member.IsActive, Is.True);
        Assert.That(member.Loans, Is.EqualTo([loan]));
    }
}
