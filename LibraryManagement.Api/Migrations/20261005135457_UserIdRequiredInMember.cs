using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LibraryManagement.Api.Migrations
{
    /// <summary>
    /// 名为 UserIdRequiredInMember 的迁移在当前代码中是空操作：Up 和 Down 均不对数据库结构或数据做任何修改。
    /// Members.UserId 的不可为空约束、唯一索引以及到 AspNetUsers 的外键实际均已由前一个迁移 LinkMemberToUser 建立；
    /// 本迁移仅作为占位迁移保留，其 Designer 目标模型相较前一个迁移没有新增 schema 变化，使用时应按无操作迁移对待。
    /// </summary>
    public partial class UserIdRequiredInMember : Migration
    {
        /// <summary>
        /// 升级：当前为空操作，不执行任何建表、改列、增减索引或约束的操作，也不变更任何数据，既有数据库结构与数据保持不变。
        /// </summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Up 为空：未包含任何 schema 或数据变更；会员 UserId 的非空要求实际来自前一个迁移 LinkMemberToUser，而不是本迁移。

        }

        /// <summary>
        /// 回滚：当前同样为空操作，不删除、重建或恢复任何表、列、索引、约束及数据，回滚前后的数据库结构一致。
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Down 为空：回滚本迁移不会撤销任何约束或其他 schema 变更，数据库对象与数据均不受影响。

        }
    }
}
