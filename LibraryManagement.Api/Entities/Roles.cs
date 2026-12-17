namespace LibraryManagement.Api.Entities;

/// <summary>
/// 系统内置角色名称常量，与 Identity 角色表、JWT 角色声明及授权规则共用同一组字符串。
/// </summary>
/// <remarks>
/// 这两个角色通过 <c>LibraryDbContext.OnModelCreating</c> 的 HasData 随迁移写入 AspNetRoles。
/// 修改常量值会同时影响角色种子、已签发令牌中的角色声明和授权校验，必须保持数据库角色名一致。
/// </remarks>
public static class Roles
{
    /// <summary>普通会员角色：通过公开注册接口创建，可登录并查看自己的借阅记录，不能访问馆员管理接口。</summary>
    public const string Member = "Member";

    /// <summary>馆员角色：可管理分类、图书、作者、会员与借阅，并可注册新的馆员账号。</summary>
    public const string Librarian = "Librarian";
}
