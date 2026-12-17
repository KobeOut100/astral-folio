using LibraryManagement.Api.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Api.DataAccess;

/// <summary>
/// 应用程序的 EF Core 数据库上下文：继承自 <see cref="IdentityDbContext{TUser}"/>，
/// 同时承载 Identity 相关表（AspNetUsers、AspNetRoles 等）与图书管理业务表。
/// </summary>
/// <remarks>
/// 业务表包括 Categories、Authors、Books、Members、Loans，以及 Book 与 Author 之间由 EF Core
/// 约定生成的隐式多对多连接表 AuthorBook。除本类 <see cref="OnModelCreating"/> 中的显式配置外，
/// 其余主键、外键、索引与级联删除行为均由 EF Core 约定和迁移快照决定；
/// 领域属性（如字符串长度、AvailableCopies 取值范围）没有数据库级约束，主要由应用层/校验器保证。
/// </remarks>
public class LibraryDbContext : IdentityDbContext<ApplicationUser>
{
    /// <summary>
    /// 使用由依赖注入容器提供的选项构造数据库上下文。
    /// </summary>
    /// <param name="options">包含 Npgsql 连接配置与上下文生命周期配置的选项。</param>
    public LibraryDbContext(
        DbContextOptions<LibraryDbContext> options) : base(options)
    {
        
    }

    /// <summary>图书分类表，对应分类 CRUD 端点。</summary>
    public DbSet<Category> Categories => Set<Category>();

    /// <summary>作者表，作者与图书通过隐式连接表 AuthorBook 构成多对多关系。</summary>
    public DbSet<Author> Authors => Set<Author>();

    /// <summary>图书表，保存馆藏总册数、可借册数、所属分类并关联作者。</summary>
    public DbSet<Book> Books => Set<Book>();

    /// <summary>会员表，每个会员通过必需的 UserId 与一个 Identity 用户一对一绑定。</summary>
    public DbSet<Member> Members => Set<Member>();

    /// <summary>借阅记录表，关联借阅图书与会员并记录借出、到期与归还日期。</summary>
    public DbSet<Loan> Loans => Set<Loan>();

    /// <summary>
    /// 配置实体关系、默认数据与数据库约束。
    /// </summary>
    /// <param name="builder">用于构建 EF Core 模型元数据的构建器。</param>
    /// <remarks>
    /// 先调用基类实现以保留 Identity 的全部表、索引与关系配置，再追加业务模型配置。
    /// </remarks>
    protected override void OnModelCreating(ModelBuilder builder)
    {
        // 必须先执行基类配置，注册 Identity 的实体、键与索引，后续配置在其基础上叠加。
        base.OnModelCreating(builder);

        // 配置 Member 与 ApplicationUser 的一对一关系（无反向导航属性）：
        // 以 Member.UserId 作为外键，EF Core 会为其建立唯一索引（迁移中为 IX_Members_UserId）；
        // 由于 UserId 为不可空字符串，关系为必需，删除用户时按约定级联删除对应会员记录。
        builder
            .Entity<Member>()
            .HasOne<ApplicationUser>()
            .WithOne()
            .HasForeignKey<Member>(member => member.UserId);

        // 通过 HasData 写入两个固定 Id 的内置角色，随迁移生成并插入 AspNetRoles，
        // 使 JWT 登录时按角色名分配角色以及 AddToRoleAsync 在空库上也能成功。
        // NormalizedName 使用大写形式，与 Identity 的角色名规范化查询保持一致；
        // ConcurrencyStamp 固定为常量，便于模型快照与迁移保持确定性。
        builder
            .Entity<IdentityRole>()
            .HasData(
                new IdentityRole
                {
                    Id = "bf542e02-37f0-4fe8-807c-73eed1c09356",
                    Name = Entities.Roles.Member,
                    NormalizedName = Entities.Roles.Member.ToUpper(),
                    ConcurrencyStamp = "01def283-aa36-4b88-b2ea-a053cab46da2"
                },
                new IdentityRole
                {
                    Id = "132d1719-e810-4f6d-9fc1-72781b08b0d7",
                    Name = Entities.Roles.Librarian,
                    NormalizedName = Entities.Roles.Librarian.ToUpper(),
                    ConcurrencyStamp = "5647f8af-22fb-4e7b-ae18-c0fb035407e9"
                });
    }
}
