using Microsoft.AspNetCore.Identity;

namespace LibraryManagement.Api.Entities;

/// <summary>
/// 应用程序的 Identity 用户实体，继承自 <see cref="IdentityUser"/>（主键为字符串 GUID）。
/// </summary>
/// <remarks>
/// 当前未扩展任何自定义字段，用户信息（Email、UserName、密码哈希、安全戳等）全部由基类提供并映射到
/// AspNetUsers 表。用户名与邮箱在注册时均使用登录邮箱；用户可被授予 Member 或 Librarian 角色，
/// 其中 Member 角色用户通过 <see cref="Member"/>.UserId 与会员记录一对一关联。
/// </remarks>
public class ApplicationUser : IdentityUser
{
}
