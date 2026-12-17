using ErrorOr;
using LibraryManagement.Api.Common;
using LibraryManagement.Api.DataAccess;
using LibraryManagement.Api.DTOs.Members;
using LibraryManagement.Api.DTOs.Users;
using LibraryManagement.Api.Entities;
using LibraryManagement.Api.Errors;
using LibraryManagement.Api.Mapping;
using LibraryManagement.Api.Services.Contracts;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace LibraryManagement.Api.Services;

/// <summary>
/// 认证服务实现：使用 ASP.NET Core Identity 的 UserManager 创建用户并分配角色，
/// 在事务中联动创建会员档案，并在登录时校验密码、签发 JWT。
/// </summary>
/// <param name="userManager">Identity 用户管理器，负责用户创建、密码校验和角色查询与分配。</param>
/// <param name="dbContext">作用域内的数据库上下文，与 Identity 存储共用，用于事务和会员档案读写。</param>
/// <param name="mapper">会员实体到 <see cref="ReadMemberDto"/> 的映射器。</param>
/// <param name="jwtSettings">JWT 签发配置，包含密钥、颁发者、受众和有效分钟数。</param>
public class AuthenticationService(
    UserManager<ApplicationUser> userManager,
    LibraryDbContext dbContext,
    MemberMapper mapper,
    IOptions<JwtSettings> jwtSettings) : IAuthenticationService
{
    /// <summary>
    /// 在显式数据库事务中注册会员账户并创建其会员档案。
    /// </summary>
    /// <param name="registerDto">会员姓名、邮箱和密码。</param>
    /// <returns>
    /// 成功时返回新建会员的 <see cref="ReadMemberDto"/>；
    /// Identity 创建用户失败时返回 Validation 类型的错误（RegistrationFailed）。
    /// </returns>
    /// <remarks>
    /// 先创建 Member 角色的 Identity 用户，再保存 IsActive 为 true 且 UserId 指向该用户的 Member 实体。
    /// 事务在最后显式提交，未提交即释放（提前返回或异常）会使用户写入和会员写入一起回滚。
    /// 注意 RegisterUserAsync 未检查 AddToRoleAsync 的返回结果，角色分配失败不会使本方法返回错误。
    /// </remarks>
    public async Task<ErrorOr<ReadMemberDto>> RegisterMemberAsync(
        RegisterMemberUserDto registerDto)
    {
        // 开启显式事务：Identity 用户写入与会员档案写入共用同一作用域的 LibraryDbContext，需要整体提交或回滚。
        using var transaction = await dbContext.Database.BeginTransactionAsync();

        // 先创建 Identity 用户并尝试分配 Member 角色；若用户创建失败则直接返回错误，事务随 using 释放而回滚。
        var userRegistrationResult = await RegisterUserAsync(
            registerDto.Email, registerDto.Password, Roles.Member);

        // Identity 创建失败（如邮箱重复或密码不符合策略）时返回首个 Validation 错误。
        if (userRegistrationResult.IsError)
        {
            return userRegistrationResult.FirstError;
        }

        var user = userRegistrationResult.Value;

        // 创建与 Identity 用户一对一关联的会员档案，默认启用并复用用户的姓名字段。
        var member = new Member
        {
            FirstName = registerDto.FirstName,
            LastName = registerDto.LastName,
            IsActive = true,
            UserId = user.Id
        };

        // 会员档案与用户共用当前 DbContext，加入集合并 SaveChanges 时仍处于同一显式事务中。
        dbContext.Members.Add(member);

        await dbContext.SaveChangesAsync();

        // 用户与会员档案均写入成功后提交事务；此前任何异常或提前返回都会使两类写入一起回滚。
        await transaction.CommitAsync();

        // Id 已由数据库回填，映射为不暴露 UserId 和借阅列表的会员 DTO。
        return mapper.ToReadDto(member);
    }

    /// <summary>
    /// 注册图书管理员账户：创建 Identity 用户并尝试分配 Librarian 角色。
    /// </summary>
    /// <param name="registerDto">管理员邮箱和密码。</param>
    /// <returns>
    /// 成功时返回 <see cref="Created"/>；
    /// Identity 创建用户失败时返回 Validation 类型的错误（RegistrationFailed）。
    /// </returns>
    /// <remarks>
    /// 不创建会员档案，也没有显式事务；是否允许调用由控制器上的 Librarian 角色授权负责。
    /// RegisterUserAsync 忽略 AddToRoleAsync 的结果，因此角色分配失败时本方法仍可能返回成功。
    /// </remarks>
    public async Task<ErrorOr<Created>> RegisterLibrarianAsync(
        RegisterLibrarianUserDto registerDto)
    {
        // 复用用户注册流程创建 Librarian 角色的用户；本流程不写入 Member 表。
        var userRegistrationResult = await RegisterUserAsync(
            registerDto.Email, registerDto.Password, Roles.Librarian);

        // 创建失败时向上返回 Identity 的首个校验错误。
        if(userRegistrationResult.IsError)
        {
            return userRegistrationResult.FirstError;
        }

        // 账户已写入，返回 Created 标记，由控制器转换为 HTTP 201。
        return Result.Created;
    }

    /// <summary>
    /// 校验邮箱和密码，成功后为用户的第一个角色签发 JWT。
    /// </summary>
    /// <param name="loginDto">登录邮箱与明文密码。</param>
    /// <returns>
    /// 成功时返回 JWT 字符串；
    /// 邮箱不存在或密码不匹配时统一返回 Unauthorized 类型的 InvalidCredentials 错误。
    /// </returns>
    /// <remarks>
    /// 两种失败原因返回相同错误，避免暴露邮箱是否已注册。
    /// 当前实现未检查账户锁定、邮箱确认或关联会员是否停用；若用户没有任何角色，roles.First() 会抛出异常。
    /// </remarks>
    public async Task<ErrorOr<string>> LoginAsync(LoginDto loginDto)
    {
        // 按规范化邮箱查找 Identity 用户；不存在时返回统一凭据错误，不区分邮箱错误与密码错误。
        var user = await userManager.FindByEmailAsync(loginDto.Email);

        // 邮箱不存在时返回 Unauthorized（HTTP 401），避免泄露账户是否存在。
        if (user is null)
        {
            return AuthenticationErrors.InvalidCredentials();
        }

        // 校验明文密码与存储的哈希是否匹配；失败同样返回 InvalidCredentials。
        var isPasswordValid = await userManager.CheckPasswordAsync(
            user, loginDto.Password);

        // 密码不匹配时返回与邮箱不存在完全相同的 Unauthorized 错误。
        if (!isPasswordValid)
        {
            return AuthenticationErrors.InvalidCredentials();
        }

        // 读取用户角色并取第一个写入令牌；若没有任何角色，First() 将抛出 InvalidOperationException。
        var roles = await userManager.GetRolesAsync(user);
        var role = roles.First();

        // 生成并返回包含用户 Id、邮箱、角色声明的签名 JWT。
        return GenerateToken(user, role);
    }

    /// <summary>
    /// 创建 Identity 用户并尝试将其加入指定角色。
    /// </summary>
    /// <param name="email">同时用作 Email 和 UserName 的登录邮箱。</param>
    /// <param name="password">明文密码，由 Identity 校验策略并哈希存储。</param>
    /// <param name="role">要分配的角色名（Member 或 Librarian）。</param>
    /// <returns>
    /// 创建成功时返回已持久化的 ApplicationUser；
    /// CreateAsync 失败时返回 Validation 类型的错误（RegistrationFailed），描述取自 Identity 的首个错误。
    /// </returns>
    /// <remarks>
    /// 仅检查 CreateAsync 的结果；AddToRoleAsync 的返回值被忽略，角色分配失败时仍会返回用户。
    /// </remarks>
    private async Task<ErrorOr<ApplicationUser>> RegisterUserAsync(
        string email, string password, string role)
    {
        // 使用邮箱同时作为登录用户名和邮箱地址，其余 Identity 字段由 UserManager 填充默认值。
        var user = new ApplicationUser
        {
            Email = email,
            UserName = email
        };

        // 由 UserManager 校验密码策略并写入用户及规范化字段；失败时取首个错误描述包装为 Validation 错误。
        var result = await userManager.CreateAsync(user, password);

        // 用户创建失败时立即返回，此时尚未进行角色分配。
        if (!result.Succeeded)
        {
            return AuthenticationErrors.RegistrationFailed(
                result.Errors.First().Description);
        }

        // 尝试将用户加入指定角色；此处未检查 AddToRoleAsync 的 IdentityResult，角色分配失败也会继续返回用户。
        await userManager.AddToRoleAsync(user, role);

        // 返回已创建并带有数据库生成 Id 的用户实体。
        return user;
    }

    /// <summary>
    /// 为已通过密码校验的用户签发 HS256 对称密钥签名的 JWT。
    /// </summary>
    /// <param name="user">已认证的 Identity 用户。</param>
    /// <param name="role">要写入角色声明的角色名。</param>
    /// <returns>紧凑序列化的 JWT 字符串，不包含 Bearer 前缀。</returns>
    /// <remarks>
    /// 声明包含 sub（用户 Id）、email 和 ClaimTypes.Role 角色声明；
    /// issuer、audience、过期时间来自 JwtSettings，过期时刻为当前 UTC 时间加 ExpirationMinutes。
    /// 签名密钥为 JwtSettings.Key 的 UTF-8 字节，由 Program.cs 的 JwtBearer 参数负责验签与声明校验。
    /// </remarks>
    private string GenerateToken(ApplicationUser user, string role)
    {
        // 构建 JWT 声明：sub 放用户 Id，email 放邮箱，ClaimTypes.Role 用于基于角色的授权检查。
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Email, user.Email!),
            new(ClaimTypes.Role, role),
        };

        // 将配置中的对称密钥按 UTF-8 编码为字节，并指定 HMAC-SHA256 作为签名算法。
        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(jwtSettings.Value.Key));
        var credentials = new SigningCredentials(
            key, SecurityAlgorithms.HmacSha256);

        // 设置颁发者、受众、声明集合以及 UTC 过期时间（当前时间加 ExpirationMinutes），并附加签名凭据。
        var token = new JwtSecurityToken(
            issuer: jwtSettings.Value.Issuer,
            audience: jwtSettings.Value.Audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(jwtSettings.Value.ExpirationMinutes),
            signingCredentials: credentials);

        // 将 JwtSecurityToken 序列化为紧凑的 Base64Url 编码字符串返回。
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
 