using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LibraryManagement.Api.Migrations
{
    /// <summary>
    /// 将会员档案与 Identity 登录用户关联的迁移：为 Members 表新增必填的 UserId（text）列，建立唯一索引 IX_Members_UserId 以及指向 AspNetUsers.Id 的级联删除外键，
    /// 从数据库层实现一个登录用户最多对应一个会员档案的一对一关系。本次迁移不改动 AspNetUsers 表，也不包含为既有会员自动匹配或回填真实用户 Id 的步骤，Members 已有数据时直接执行存在失败风险。
    /// </summary>
    public partial class LinkMemberToUser : Migration
    {
        /// <summary>
        /// 升级：依次添加 Members.UserId 非空列、其唯一索引和到 AspNetUsers.Id 的级联外键；按“列—索引—外键”的顺序创建，因为索引和外键都依赖新列。
        /// 对已有数据的表执行时，AddColumn 会为所有既有会员行的 UserId 填充默认值空字符串：若存在两条及以上会员记录，唯一索引会因重复的空字符串而创建失败；
        /// 即使只有一条既有会员记录，空字符串也无法匹配任何正常的 AspNetUsers.Id，随后创建外键同样会失败。因此已有会员记录的数据库不能直接应用该迁移：它只适用于 Members 为空的场景，否则需要人工调整迁移或补充数据迁移步骤。
        /// </summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 为 Members 表新增 UserId 列：类型为 text、不可为空，并声明默认值为空字符串，用于关联 AspNetUsers.Id。
            // 新增列时会把表内既有会员行的该列全部填成默认空字符串；原迁移未包含回填真实用户 Id 的数据迁移。
            migrationBuilder.AddColumn<string>(
                name: "UserId",
                table: "Members",
                type: "text",
                nullable: false,
                defaultValue: "");

            // 在 Members.UserId 上创建唯一索引 IX_Members_UserId：保证每个登录用户最多绑定一个会员档案，实现一对一关系，并加速按用户 Id 查询会员。
            // 唯一性要求所有会员行的 UserId 互不相同，因此多行共享默认空字符串时该索引无法创建。
            migrationBuilder.CreateIndex(
                name: "IX_Members_UserId",
                table: "Members",
                column: "UserId",
                unique: true);

            // 为 Members.UserId 添加外键 FK_Members_AspNetUsers_UserId，引用 AspNetUsers.Id，并设置级联删除：
            // 删除登录用户时会一并删除其会员档案，而该会员名下的借阅记录又由 Loans 的会员外键级联删除。
            // 外键在列和唯一索引之后添加，要求每条会员记录的 UserId 都已存在于 AspNetUsers.Id；默认空字符串会使既有会员记录违反外键。
            migrationBuilder.AddForeignKey(
                name: "FK_Members_AspNetUsers_UserId",
                table: "Members",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <summary>
        /// 回滚：按与升级相反的顺序先删除 Members 到 AspNetUsers 的外键，再删除 UserId 唯一索引，最后删除 UserId 列，移除会员与登录用户的全部关联信息。
        /// 删除列会永久丢失每个会员对应的用户 Id，但不会删除 Members 行本身或其他会员字段，也不会修改 AspNetUsers 账号数据。
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // 先删除外键约束 FK_Members_AspNetUsers_UserId，解除 Members.UserId 对 AspNetUsers.Id 的引用及级联删除规则，之后才能删除索引或列。
            migrationBuilder.DropForeignKey(
                name: "FK_Members_AspNetUsers_UserId",
                table: "Members");

            // 再删除唯一索引 IX_Members_UserId，解除一个登录用户只能绑定一个会员档案的唯一性约束。
            migrationBuilder.DropIndex(
                name: "IX_Members_UserId",
                table: "Members");

            // 最后删除 Members.UserId 列，所有会员与登录用户的绑定关系数据永久丢失；Members 表、其余列、既有借阅记录和 AspNetUsers 数据均保留。
            migrationBuilder.DropColumn(
                name: "UserId",
                table: "Members");
        }
    }
}
