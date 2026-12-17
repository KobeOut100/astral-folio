using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace LibraryManagement.Api.Migrations
{
    /// <summary>
    /// 引入 ASP.NET Core Identity 认证与授权存储的迁移：创建角色、用户以及角色声明、用户声明、外部登录、用户-角色关联、用户令牌等 7 张标准 Identity 表。
    /// ApplicationUser 继承 IdentityUser 且未扩展额外字段，用户名、邮箱、密码哈希、安全戳和并发令牌等身份信息由 Identity 管理，
    /// 为后续注册、登录、JWT 签发和基于角色的授权提供持久化基础；本次迁移只建立表、外键和索引，不插入用户或角色种子数据。
    /// </summary>
    public partial class AddIdentity : Migration
    {
        /// <summary>
        /// 升级：先创建 AspNetRoles 和 AspNetUsers 两张主表，再创建 5 张依赖它们的从属表，最后创建 7 个索引；所有新表初始为空，不影响已有业务表数据。
        /// </summary>
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 创建 AspNetRoles（角色）表：保存授权角色定义。
            // Id 为不可为空的 text 主键；Name 为最大长度 256 的可空 varchar(256)；
            // NormalizedName 为规范化（通常转为大写）角色名，是可空 varchar(256)，表中由后续 RoleNameIndex 唯一索引约束；ConcurrencyStamp 为可空 text，用作乐观并发令牌。
            migrationBuilder.CreateTable(
                name: "AspNetRoles",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    NormalizedName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoles", x => x.Id);
                });

            // 创建 AspNetUsers（用户）表：保存登录账号和身份安全信息。
            // Id 为不可为空的 text 主键；UserName、NormalizedUserName、Email、NormalizedEmail 均为最大长度 256 的可空 varchar(256)。
            // EmailConfirmed、PhoneNumberConfirmed、TwoFactorEnabled、LockoutEnabled 为不可为空且无数据库默认值的 boolean；AccessFailedCount 为不可为空的 integer。
            // PasswordHash、SecurityStamp、ConcurrencyStamp、PhoneNumber 为可空 text；LockoutEnd 为可空 timestamp with time zone，表示账号锁定截止时间。
            migrationBuilder.CreateTable(
                name: "AspNetUsers",
                columns: table => new
                {
                    Id = table.Column<string>(type: "text", nullable: false),
                    UserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    NormalizedUserName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Email = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    NormalizedEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    EmailConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    PasswordHash = table.Column<string>(type: "text", nullable: true),
                    SecurityStamp = table.Column<string>(type: "text", nullable: true),
                    ConcurrencyStamp = table.Column<string>(type: "text", nullable: true),
                    PhoneNumber = table.Column<string>(type: "text", nullable: true),
                    PhoneNumberConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    TwoFactorEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    LockoutEnd = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LockoutEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    AccessFailedCount = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUsers", x => x.Id);
                });

            // 创建 AspNetRoleClaims（角色声明）表：以声明形式扩展角色的权限，每个角色可拥有多条声明。
            // Id 为自增 integer 主键；RoleId 为不可为空的 text，通过级联删除外键引用 AspNetRoles.Id；ClaimType、ClaimValue 为可空 text。
            migrationBuilder.CreateTable(
                name: "AspNetRoleClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    RoleId = table.Column<string>(type: "text", nullable: false),
                    ClaimType = table.Column<string>(type: "text", nullable: true),
                    ClaimValue = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetRoleClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetRoleClaims_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // 创建 AspNetUserClaims（用户声明）表：以声明形式扩展单个用户的权限，每个用户可拥有多条声明。
            // Id 为自增 integer 主键；UserId 为不可为空的 text，通过级联删除外键引用 AspNetUsers.Id；ClaimType、ClaimValue 为可空 text。
            migrationBuilder.CreateTable(
                name: "AspNetUserClaims",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<string>(type: "text", nullable: false),
                    ClaimType = table.Column<string>(type: "text", nullable: true),
                    ClaimValue = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserClaims", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AspNetUserClaims_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // 创建 AspNetUserLogins（外部登录）表：记录用户与第三方登录提供方的绑定关系。
            // LoginProvider 和 ProviderKey 均为不可为空的 text，二者组成联合主键以唯一标识一次外部登录；ProviderDisplayName 为可空 text。
            // UserId 为不可为空的 text，通过级联删除外键引用 AspNetUsers.Id。
            migrationBuilder.CreateTable(
                name: "AspNetUserLogins",
                columns: table => new
                {
                    LoginProvider = table.Column<string>(type: "text", nullable: false),
                    ProviderKey = table.Column<string>(type: "text", nullable: false),
                    ProviderDisplayName = table.Column<string>(type: "text", nullable: true),
                    UserId = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserLogins", x => new { x.LoginProvider, x.ProviderKey });
                    table.ForeignKey(
                        name: "FK_AspNetUserLogins_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // 创建 AspNetUserRoles（用户-角色关联）表：表达一个用户可拥有多个角色、一个角色可分配给多个用户的多对多关系。
            // UserId 和 RoleId 均为不可为空的 text 并组成联合主键，防止同一用户被重复授予同一角色。
            // 两列分别通过级联删除外键引用 AspNetUsers.Id 和 AspNetRoles.Id，删除用户或角色会同时清理对应关联行。
            migrationBuilder.CreateTable(
                name: "AspNetUserRoles",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "text", nullable: false),
                    RoleId = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserRoles", x => new { x.UserId, x.RoleId });
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_AspNetUserRoles_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // 创建 AspNetUserTokens（用户令牌）表：保存由外部认证提供方或登录流程为用户签发并关联到指定登录提供方的令牌。
            // UserId、LoginProvider、Name 均为不可为空的 text 并组成联合主键；Value 为可空 text；UserId 通过级联删除外键引用 AspNetUsers.Id。
            migrationBuilder.CreateTable(
                name: "AspNetUserTokens",
                columns: table => new
                {
                    UserId = table.Column<string>(type: "text", nullable: false),
                    LoginProvider = table.Column<string>(type: "text", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    Value = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AspNetUserTokens", x => new { x.UserId, x.LoginProvider, x.Name });
                    table.ForeignKey(
                        name: "FK_AspNetUserTokens_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            // 为 AspNetRoleClaims.RoleId 创建非唯一索引：加速按角色查询其声明，并支撑引用 AspNetRoles 的外键检查与级联删除。
            migrationBuilder.CreateIndex(
                name: "IX_AspNetRoleClaims_RoleId",
                table: "AspNetRoleClaims",
                column: "RoleId");

            // 在 AspNetRoles.NormalizedName 上创建唯一索引 RoleNameIndex：保证规范化角色名唯一，防止出现重名角色，并加速 Identity 按规范化角色名查找。
            migrationBuilder.CreateIndex(
                name: "RoleNameIndex",
                table: "AspNetRoles",
                column: "NormalizedName",
                unique: true);

            // 为 AspNetUserClaims.UserId 创建非唯一索引：加速按用户查询其声明，并支撑引用 AspNetUsers 的外键检查与级联删除。
            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserClaims_UserId",
                table: "AspNetUserClaims",
                column: "UserId");

            // 为 AspNetUserLogins.UserId 创建非唯一索引：加速按用户查询其外部登录绑定，并支撑引用 AspNetUsers 的外键检查与级联删除。
            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserLogins_UserId",
                table: "AspNetUserLogins",
                column: "UserId");

            // 为 AspNetUserRoles.RoleId 创建非唯一索引：联合主键已覆盖 UserId 前缀，本索引加速按角色反查用户并支撑 AspNetRoles 外键的检查与级联删除。
            migrationBuilder.CreateIndex(
                name: "IX_AspNetUserRoles_RoleId",
                table: "AspNetUserRoles",
                column: "RoleId");

            // 在 AspNetUsers.NormalizedEmail 上创建非唯一索引 EmailIndex：加速按规范化邮箱查找用户；本迁移未对其设置唯一约束，邮箱唯一性不由该索引保证。
            migrationBuilder.CreateIndex(
                name: "EmailIndex",
                table: "AspNetUsers",
                column: "NormalizedEmail");

            // 在 AspNetUsers.NormalizedUserName 上创建唯一索引 UserNameIndex：保证规范化用户名唯一，防止重复注册同一登录名，并加速 Identity 按用户名登录时的查找。
            migrationBuilder.CreateIndex(
                name: "UserNameIndex",
                table: "AspNetUsers",
                column: "NormalizedUserName",
                unique: true);
        }

        /// <summary>
        /// 回滚：先删除 5 张依赖 AspNetRoles 或 AspNetUsers 的从属表，再删除两张主表；随表的索引和外键一并移除。
        /// 全部用户账号、角色、声明、外部登录绑定、用户-角色分配和用户令牌数据都将永久丢失，已有业务表不受影响。
        /// </summary>
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // 先删除依赖角色表的 AspNetRoleClaims，移除全部角色声明、IX_AspNetRoleClaims_RoleId 索引及指向 AspNetRoles 的外键。
            migrationBuilder.DropTable(
                name: "AspNetRoleClaims");

            // 删除依赖用户表的 AspNetUserClaims，移除全部用户声明、IX_AspNetUserClaims_UserId 索引及指向 AspNetUsers 的外键。
            migrationBuilder.DropTable(
                name: "AspNetUserClaims");

            // 删除依赖用户表的 AspNetUserLogins，移除全部外部登录绑定、IX_AspNetUserLogins_UserId 索引及指向 AspNetUsers 的外键。
            migrationBuilder.DropTable(
                name: "AspNetUserLogins");

            // 删除同时依赖用户表和角色表的 AspNetUserRoles，移除全部用户-角色分配、联合主键及两个外键。
            migrationBuilder.DropTable(
                name: "AspNetUserRoles");

            // 删除依赖用户表的 AspNetUserTokens，移除全部用户令牌、联合主键及指向 AspNetUsers 的外键。
            migrationBuilder.DropTable(
                name: "AspNetUserTokens");

            // 所有从属表删除完毕后再删除 AspNetRoles（角色）主表，随 RoleNameIndex 唯一索引一并移除，全部角色数据永久丢失。
            migrationBuilder.DropTable(
                name: "AspNetRoles");

            // 最后删除 AspNetUsers（用户）主表，随 EmailIndex、UserNameIndex 索引一并移除，全部用户账号数据永久丢失；此时已无外键依赖该表。
            migrationBuilder.DropTable(
                name: "AspNetUsers");
        }
    }
}
