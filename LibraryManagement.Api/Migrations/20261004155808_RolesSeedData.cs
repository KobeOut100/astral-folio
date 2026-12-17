using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LibraryManagement.Api.Migrations
{
    /// <summary>
    /// 角色种子数据迁移：向 Identity 角色表 AspNetRoles 插入 Librarian（图书管理员）和 Member（普通会员）两条固定角色记录，
    /// 使应用在迁移后即具备基于角色的授权定义。两条记录与 LibraryDbContext.OnModelCreating 中 IdentityRole 的 HasData 配置一一对应，
    /// 固定主键和并发戳保证种子数据在不同数据库间保持一致，并可在注册用户或初始化管理员时由 UserManager 分配给账号。本迁移不改变任何表结构。
    /// </summary>
    public partial class RolesSeedData : Migration
    {
        /// <summary>
        /// 升级：向 AspNetRoles 插入两条带有固定 Id、ConcurrencyStamp、Name 和 NormalizedName 的角色记录，不新增表、列、索引或外键，也不创建用户及用户-角色分配。
        /// 在空库或不存在同 Id、同规范化名称角色的数据库上执行会成功；若库中已存在相同主键或相同 NormalizedName 的角色，插入将违反主键或 RoleNameIndex 唯一约束而失败。
        /// </summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 向 AspNetRoles 写入两条应用内置角色种子记录：显式提供 Id（固定 GUID 字符串主键）、ConcurrencyStamp（固定并发令牌）、Name（角色显示名）和 NormalizedName（大写规范化名）。
            // NormalizedName 用于 Identity 按规范化名称查找角色并受 RoleNameIndex 唯一约束保护；两条记录的 Id、Name、NormalizedName 和并发戳均与 DbContext 的 HasData 模型配置保持一致。
            migrationBuilder.InsertData(
                table: "AspNetRoles",
                columns: new[] { "Id", "ConcurrencyStamp", "Name", "NormalizedName" },
                values: new object[,]
                {
                    // Librarian（图书管理员）：面向负责管理图书、作者、分类、会员及借阅业务的工作人员账号，固定主键为 132d1719-e810-4f6d-9fc1-72781b08b0d7，规范化名为 LIBRARIAN。
                    { "132d1719-e810-4f6d-9fc1-72781b08b0d7", "5647f8af-22fb-4e7b-ae18-c0fb035407e9", "Librarian", "LIBRARIAN" },
                    // Member（普通会员）：面向借阅图书的普通会员账号，固定主键为 bf542e02-37f0-4fe8-807c-73eed1c09356，规范化名为 MEMBER。
                    { "bf542e02-37f0-4fe8-807c-73eed1c09356", "01def283-aa36-4b88-b2ea-a053cab46da2", "Member", "MEMBER" }
                });
        }

        /// <summary>
        /// 回滚：按固定主键 Id 从 AspNetRoles 依次删除 Librarian 和 Member 两条种子角色记录，表结构保持不变。
        /// 如果已有用户被授予这些角色或配置了角色声明，对应的 AspNetUserRoles、AspNetRoleClaims 行会随角色外键级联删除，这些角色相关的用户-角色分配和角色声明数据永久丢失，但用户账号本身不受影响。
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // 按主键 Id 删除 Librarian 种子角色（132d1719-e810-4f6d-9fc1-72781b08b0d7）；引用它的用户-角色关联和角色声明会经外键级联删除一并丢失。
            migrationBuilder.DeleteData(
                table: "AspNetRoles",
                keyColumn: "Id",
                keyValue: "132d1719-e810-4f6d-9fc1-72781b08b0d7");

            // 按主键 Id 删除 Member 种子角色（bf542e02-37f0-4fe8-807c-73eed1c09356）；同样级联清理其用户-角色关联和角色声明，但不会删除任何用户账号。
            migrationBuilder.DeleteData(
                table: "AspNetRoles",
                keyColumn: "Id",
                keyValue: "bf542e02-37f0-4fe8-807c-73eed1c09356");
        }
    }
}
