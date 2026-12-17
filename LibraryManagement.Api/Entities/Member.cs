namespace LibraryManagement.Api.Entities;

/// <summary>
/// 会员实体：保存姓名与启用状态，并通过 <see cref="UserId"/> 与一个 Identity 用户一对一绑定。
/// </summary>
/// <remarks>
/// 会员注册时同时创建 Identity 用户（Member 角色）与本记录；删除会员的 API 实际执行停用（IsActive=false），
/// 不会物理删除本行，只有不存在未归还借阅时才允许停用。UserId 在数据库中具有唯一索引且为必需外键。
/// </remarks>
public class Member
{
    /// <summary>会员主键，由数据库自增生成。</summary>
    public int Id { get; set; }

    /// <summary>名（必填）；请求校验非空且最长 50 个字符，数据库列为 text。</summary>
    public required string FirstName { get; set; }

    /// <summary>姓（必填）；请求校验非空且最长 50 个字符，数据库列为 text。</summary>
    public required string LastName { get; set; }

    /// <summary>是否启用；停用后的会员不能创建新借阅，但已有借阅仍可归还，可通过恢复端点重新启用。</summary>
    public bool IsActive { get; set; }

    /// <summary>该会员的借阅记录集合（一对多导航属性），默认初始化为空集合。</summary>
    public ICollection<Loan> Loans { get; set; } = [];

    /// <summary>关联的 Identity 用户主键（必填，一对一外键并带唯一索引）；删除用户时数据库约定级联删除会员。</summary>
    public required string UserId { get; set; } 
}
