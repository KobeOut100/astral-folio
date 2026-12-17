using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LibraryManagement.Api.Migrations
{
    /// <summary>
    /// 初始数据库迁移：建立图书馆管理系统的核心基础字典表。
    /// 先创建 Authors（作者）和 Categories（图书分类）两张独立表，为后续 Books 及作者-图书关联表提供主键引用目标。
    /// 本次迁移只建立表结构与主键，不包含种子数据。
    /// </summary>
    public partial class InitialCreate : Migration
    {
        /// <summary>
        /// 升级：创建 Authors 和 Categories 表及其自增主键；两张表初始均为空，不会修改或迁移任何既有数据。
        /// </summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 创建 Authors（作者）表：保存作者的名、姓以及可选的出生年份。
            // Id 是 PostgreSQL 自增整数主键；FirstName、LastName 为不可为空的 text；YearOfBirth 为可为空的 integer。
            migrationBuilder.CreateTable(
                name: "Authors",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    FirstName = table.Column<string>(type: "text", nullable: false),
                    LastName = table.Column<string>(type: "text", nullable: false),
                    YearOfBirth = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Authors", x => x.Id);
                });

            // 创建 Categories（图书分类）表：保存图书分类名称，供后续 Books.CategoryId 引用。
            // Id 是自增整数主键；Name 为不可为空的 text。
            migrationBuilder.CreateTable(
                name: "Categories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Name = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Categories", x => x.Id);
                });
        }

        /// <summary>
        /// 回滚：删除 Authors 和 Categories 表及其主键，两张表中的全部数据将永久丢失。
        /// 回滚到本迁移之前时，依赖这些表的后续迁移需先完成回滚。
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // 删除 Authors（作者）表，同时移除其主键约束，表内全部作者记录随之丢失。
            migrationBuilder.DropTable(
                name: "Authors");

            // 删除 Categories（图书分类）表，同时移除其主键约束，表内全部分类记录随之丢失。
            migrationBuilder.DropTable(
                name: "Categories");
        }
    }
}
