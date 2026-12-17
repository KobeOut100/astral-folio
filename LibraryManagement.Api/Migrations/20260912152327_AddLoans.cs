using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LibraryManagement.Api.Migrations
{
    /// <summary>
    /// 新增借阅记录的迁移：创建 Loans（借阅）表，记录图书与会员之间的借出、应还和归还日期。
    /// 通过 BookId、MemberId 外键分别关联前面迁移已创建的 Books 和 Members，并为两个外键列建立索引以支持按图书或会员查询。
    /// </summary>
    public partial class AddLoans : Migration
    {
        /// <summary>
        /// 升级：创建 Loans 表及其主键、两个级联删除外键和两个外键列索引；新表初始为空，不改动 Books 和 Members 中的既有数据。
        /// 外键采用级联删除：删除图书或会员时，其名下所有借阅记录也会一并删除。
        /// </summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 创建 Loans（借阅）表：每一行代表某位会员借阅某本图书的一次借阅记录。
            // Id 是自增整数主键；BookId、MemberId 为不可为空的 integer，分别通过外键引用 Books.Id 和 Members.Id，均设置级联删除。
            // LoanDate、DueDate 为不可为空的 date，分别表示借出日期和应还日期；ReturnDate 为可空的 date，NULL 表示尚未归还。
            // 在借、已归还、逾期等状态由 ReturnDate 和 DueDate 在应用层推导，表中没有状态列；除自增 Id 外，其余列均未声明数据库默认值，插入时需显式提供。
            migrationBuilder.CreateTable(
                name: "Loans",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BookId = table.Column<int>(type: "integer", nullable: false),
                    MemberId = table.Column<int>(type: "integer", nullable: false),
                    LoanDate = table.Column<DateOnly>(type: "date", nullable: false),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ReturnDate = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Loans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Loans_Books_BookId",
                        column: x => x.BookId,
                        principalTable: "Books",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Loans_Members_MemberId",
                        column: x => x.MemberId,
                        principalTable: "Members",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // 为 Loans.BookId 创建非唯一索引：加速按图书查询借阅记录，并支撑 BookId 外键的引用检查和级联删除。
            migrationBuilder.CreateIndex(
                name: "IX_Loans_BookId",
                table: "Loans",
                column: "BookId");

            // 为 Loans.MemberId 创建非唯一索引：加速按会员查询借阅记录，并支撑 MemberId 外键的引用检查和级联删除；索引在表及外键创建完成后建立。
            migrationBuilder.CreateIndex(
                name: "IX_Loans_MemberId",
                table: "Loans",
                column: "MemberId");
        }

        /// <summary>
        /// 回滚：删除 Loans 表及其主键、两个外键和两个索引，表内全部借阅记录永久丢失；Books 与 Members 表及其数据保持不变。
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // 删除 Loans（借阅）表，同时移除 IX_Loans_BookId、IX_Loans_MemberId 索引及两个外键约束，全部借阅历史永久丢失。
            migrationBuilder.DropTable(
                name: "Loans");
        }
    }
}
