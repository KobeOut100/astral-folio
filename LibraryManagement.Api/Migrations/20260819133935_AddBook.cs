using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LibraryManagement.Api.Migrations
{
    /// <summary>
    /// 新增图书与作者-图书关联的迁移：在 Authors、Categories 已存在的基础上创建 Books（图书）表及其分类外键，
    /// 并创建 AuthorBook 联结表来表达图书与作者的多对多关系，同时为两个外键列建立查询索引。
    /// </summary>
    public partial class AddBook : Migration
    {
        /// <summary>
        /// 升级：创建 Books 和 AuthorBook 表及其主键、外键与索引；两张新表初始为空，不改动 Authors 与 Categories 中的既有数据。
        /// 外键均使用级联删除：删除分类会级联删除其下图书，删除图书或作者会级联清理相应的 AuthorBook 关联行。
        /// </summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 创建 Books（图书）表：保存书名、馆藏总副本数、当前可借副本数及所属分类。
            // Id 是自增整数主键；Title 为不可为空的 text；AvailableCopies 和 TotalCopies 为不可为空且无默认值的 integer，分别表示当前可借副本数和馆藏总副本数。
            // CategoryId 为不可为空的 integer，通过命名外键引用 Categories.Id 并启用级联删除：分类被删除时，其下所有图书一并删除。
            // 本次迁移未添加副本数范围或 AvailableCopies 不超过 TotalCopies 的检查约束。
            migrationBuilder.CreateTable(
                name: "Books",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Title = table.Column<string>(type: "text", nullable: false),
                    AvailableCopies = table.Column<int>(type: "integer", nullable: false),
                    TotalCopies = table.Column<int>(type: "integer", nullable: false),
                    CategoryId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Books", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Books_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "Categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // 创建 AuthorBook 多对多联结表：每一行表示某本书由某位作者参与创作，表中没有额外的业务负载列。
            // AuthorsId 和 BooksId 均为不可为空的 integer，二者组成联合主键以防止同一作者与同一图书重复关联；
            // Books 必须先于本表创建，因为 BooksId 外键引用 Books.Id；Authors 已由 InitialCreate 创建。
            // 两个外键均启用级联删除：删除作者会清理其所有 AuthorBook 行，删除图书也会清理其全部作者关联行。
            migrationBuilder.CreateTable(
                name: "AuthorBook",
                columns: table => new
                {
                    AuthorsId = table.Column<int>(type: "integer", nullable: false),
                    BooksId = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuthorBook", x => new { x.AuthorsId, x.BooksId });
                    table.ForeignKey(
                        name: "FK_AuthorBook_Authors_AuthorsId",
                        column: x => x.AuthorsId,
                        principalTable: "Authors",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AuthorBook_Books_BooksId",
                        column: x => x.BooksId,
                        principalTable: "Books",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // 为 AuthorBook.BooksId 创建非唯一索引：加速按图书反查作者，并支撑 BooksId 外键的引用检查和级联删除。
            migrationBuilder.CreateIndex(
                name: "IX_AuthorBook_BooksId",
                table: "AuthorBook",
                column: "BooksId");

            // 为 Books.CategoryId 创建非唯一索引：加速按分类筛选图书及分类外键的引用检查和级联删除；索引在表、主键和外键创建完成后建立。
            migrationBuilder.CreateIndex(
                name: "IX_Books_CategoryId",
                table: "Books",
                column: "CategoryId");
        }

        /// <summary>
        /// 回滚：按依赖逆序先删除 AuthorBook 联结表，再删除 Books 表；两张表中的全部数据连同其索引、主键和外键都会永久丢失。
        /// Authors 与 Categories 表及其数据保持不变。
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // 先删除 AuthorBook（作者-图书关联）表，随联合主键、两个外键和 IX_AuthorBook_BooksId 索引一并移除，所有作者-图书关联数据永久丢失。
            migrationBuilder.DropTable(
                name: "AuthorBook");

            // 再删除 Books（图书）表，随主键、CategoryId 外键和 IX_Books_CategoryId 索引一并移除，所有图书数据永久丢失；Authors 和 Categories 不受影响。
            migrationBuilder.DropTable(
                name: "Books");
        }
    }
}
