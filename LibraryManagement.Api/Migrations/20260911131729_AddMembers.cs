using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LibraryManagement.Api.Migrations
{
    /// <summary>
    /// 新增会员的迁移：创建 Members（会员）表，保存会员的名、姓及是否有效状态，作为后续 Loans（借阅记录）的会员主体引用。
    /// 本次迁移仅建立表和主键，不创建会员数据；此时尚未包含登录用户关联列，UserId 将由后续 LinkMemberToUser 迁移添加。
    /// </summary>
    public partial class AddMembers : Migration
    {
        /// <summary>
        /// 升级：创建 Members 表及其自增主键；新表初始为空，不修改任何既有数据。
        /// </summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 创建 Members（会员）表：保存会员的名、姓以及会员是否启用的状态。
            // Id 是自增整数主键；FirstName、LastName 为不可为空的 text；IsActive 为不可为空且未设置数据库默认值的 boolean，插入时需显式提供。
            migrationBuilder.CreateTable(
                name: "Members",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FirstName = table.Column<string>(type: "text", nullable: false),
                    LastName = table.Column<string>(type: "text", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Members", x => x.Id);
                });
        }

        /// <summary>
        /// 回滚：删除 Members 表及其主键，表内全部会员数据永久丢失；依赖 Members 的 Loans 等后续迁移需先完成回滚。
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // 删除 Members（会员）表，同时移除主键约束，表内全部会员记录永久丢失。
            migrationBuilder.DropTable(
                name: "Members");
        }
    }
}
