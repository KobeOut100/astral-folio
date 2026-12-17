using LibraryManagement.Api.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LibraryManagement.Api.DataAccess;

/// <summary>
/// 开发环境的数据库初始化器：应用挂起的 EF Core 迁移，并幂等写入示例图书数据与默认馆员账号。
/// </summary>
/// <remarks>
/// 仅在 Development 环境下由 <c>Program.cs</c> 在应用启动时调用。所有写入都以“存在性检查”为前提，
/// 重复启动不会产生重复数据；但种子内容依赖于固定的默认密码与管理员邮箱，仅适合本地开发/演示。
/// </remarks>
public static class DataSeeder
{
    /// <summary>
    /// 应用数据库迁移并写入示例作者、分类、图书与默认馆员账号。
    /// </summary>
    /// <param name="serviceProvider">根服务提供程序，用于创建独立的依赖注入作用域。</param>
    /// <returns>表示异步初始化过程的任务；完成时迁移与种子逻辑均已执行。</returns>
    /// <remarks>
    /// 依次执行：创建作用域并解析 <see cref="LibraryDbContext"/> 与 <see cref="UserManager{TUser}"/>；
    /// 调用 <c>MigrateAsync</c> 创建或升级数据库结构；当 Authors 表为空时插入一整套关联的示例数据；
    /// 最后在默认管理员账号不存在时创建账号并加入 Librarian 角色。
    /// </remarks>
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        // 启动时的根容器是 singleton 作用域，而 DbContext 与 UserManager 是 scoped，
        // 必须创建子作用域并在结束时释放，避免解析到被根容器长期持有的 scoped 服务。
        using var scope = serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<LibraryDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        // 应用所有尚未执行的迁移（而不是 EnsureCreated），使数据库结构与 Migrations 保持一致。
        await dbContext.Database.MigrateAsync();

        // 幂等判断只看 Authors 是否存在：只要作者表非空，整个示例数据块都会被跳过。
        // 因此若数据库中已有任意作者但缺少分类/图书，这里不会补齐缺失部分。
        if(!await dbContext.Authors.AnyAsync())
        {
            var authors = new List<Author>
            {
                new Author { FirstName = "George", LastName = "Orwell", YearOfBirth = 1903 },
                new Author { FirstName = "Jane", LastName = "Austen", YearOfBirth = 1775 },
                new Author { FirstName = "Mark", LastName = "Twain", YearOfBirth = 1835 },
                new Author { FirstName = "J.R.R.", LastName = "Tolkien", YearOfBirth = 1892 },
                new Author { FirstName = "Ernest", LastName = "Hemingway", YearOfBirth = 1899 }
            };

            // 先保存作者以便从数据库取回自增 Id；后续图书通过导航属性引用这些已跟踪实体。
            await dbContext.Authors.AddRangeAsync(authors);
            await dbContext.SaveChangesAsync();

            var categories = new List<Category>
            {
                new Category { Name = "Fiction" },
                new Category { Name = "Non-Fiction" },
                new Category { Name = "Science Fiction" },
                new Category { Name = "Fantasy" },
                new Category { Name = "Biography" }
            };

            // 同样先保存分类以获得自增 Id，供图书设置外键 CategoryId。
            // 注意 Science Fiction、Non-Fiction、Biography 三个分类仅创建分类记录，未挂接示例图书。
            await dbContext.Categories.AddRangeAsync(categories);
            await dbContext.SaveChangesAsync();

            // 按名称/姓氏从已跟踪集合中取出引用，用于构造图书与作者、分类的关联。
            var fiction = categories.First(category => category.Name == "Fiction");
            var fantasy = categories.First(category => category.Name == "Fantasy");
            var nonFiction = categories.First(category => category.Name == "Non-Fiction");

            var orwell = authors.First(author => author.LastName == "Orwell");
            var austen = authors.First(author => author.LastName == "Austen");
            var tolkien = authors.First(author => author.LastName == "Tolkien");
            var hemingway = authors.First(author => author.LastName == "Hemingway");

            // 示例馆藏：Authors 是多对多导航，赋值后 EF Core 会在 AuthorBook 连接表中写入关联行；
            // AvailableCopies 与 TotalCopies 的不一致（如 4/3、3/2）用于模拟已有馆藏在借的状态，
            // 但种子并不创建对应的 Loan 记录，因此馆藏数据与借阅表并不完全对应。
            var books = new List<Book>
            {
                new Book
                {
                    Title = "1984",
                    TotalCopies = 5,
                    AvailableCopies = 5,
                    CategoryId = fiction.Id,
                    Authors = [orwell]
                },
                new Book
                {
                    Title = "Pride and Prejudice",
                    TotalCopies = 4,
                    AvailableCopies = 3,
                    CategoryId = fiction.Id,
                    Authors = [austen]
                },
                new Book
                {
                    Title = "The Lord of the Rings",
                    TotalCopies = 6,
                    AvailableCopies = 6,
                    CategoryId = fantasy.Id,
                    Authors = [tolkien]
                },
                new Book
                {
                    Title = "A Farewell to Arms",
                    TotalCopies = 3,
                    AvailableCopies = 2,
                    CategoryId = fiction.Id,
                    Authors = [hemingway]
                },
                new Book
                {
                    Title = "Animal Farm",
                    TotalCopies = 4,
                    AvailableCopies = 4,
                    CategoryId = fiction.Id,
                    Authors = [orwell]
                }
            };

            // 一次性写入全部图书及 AuthorBook 关联；作者 Mark Twain 与非虚构等分类没有示例图书。
            await dbContext.Books.AddRangeAsync(books);
            
            await dbContext.SaveChangesAsync();
        }

        // 默认馆员账号仅以固定邮箱作为存在性标识（注册时 UserName 也等于 Email）。
        const string AdminEmail = "admin@library.com";
        if(!await userManager.Users.AnyAsync(user => user.UserName == AdminEmail))
        {
            var librarian = new ApplicationUser
            {
                Email = AdminEmail,
                UserName = AdminEmail
            };

            // 通过 UserManager 创建用户以便完成密码哈希与规范化字段；
            // 种子未检查 CreateAsync/AddToRoleAsync 返回的 IdentityResult，
            // 若密码策略或角色种子不满足要求，失败会被静默忽略。
            await userManager.CreateAsync(librarian, "Admin123!");
            // Librarian 角色由 LibraryDbContext.OnModelCreating 中的 HasData 随迁移写入，
            // 正常迁移后该角色已存在。
            await userManager.AddToRoleAsync(librarian, Roles.Librarian);
        }
    }
}
