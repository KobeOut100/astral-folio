namespace LibraryManagement.Api.Common;

/// <summary>
/// JWT 签发与校验所需的配置项，对应 appsettings 中的 <c>JwtSettings</c> 配置节。
/// </summary>
/// <remarks>
/// 在组合根中通过 <c>Configure&lt;JwtSettings&gt;</c> 绑定为选项，供登录签发令牌时读取；
/// 同时在 <c>Program.cs</c> 启动时直接读取同一配置节配置 JwtBearer 校验参数。
/// 所有属性均标记为 <c>required</c>，用于在编译期要求对象初始化时显式赋值；运行时属性值由配置绑定器从配置节填充。
/// 仓库的基础配置只提供 Issuer、Audience、ExpirationMinutes；本地开发用的 Key 位于
/// appsettings.Development.json，部署到其他环境时需通过用户机密或环境变量提供。
/// </remarks>
public class JwtSettings
{
    /// <summary>对称签名密钥，必须足够长且仅通过配置或机密提供。</summary>
    public required string Key { get; set; }

    /// <summary>令牌签发者（<c>iss</c> 声明），签发与校验时必须一致。</summary>
    public required string Issuer { get; set; }

    /// <summary>令牌目标受众（<c>aud</c> 声明），签发与校验时必须一致。</summary>
    public required string Audience { get; set; }

    /// <summary>签发令牌时的有效分钟数，从签发时刻的 UTC 时间起算。</summary>
    public required int ExpirationMinutes { get; set; }
}
