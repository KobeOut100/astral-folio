using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.ServiceDiscovery;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace Microsoft.Extensions.Hosting;

/// <summary>
/// 为 Aspire 托管的应用提供共享的默认服务配置和开发期健康检查端点映射，
/// 涵盖 OpenTelemetry 可观测性、默认健康检查、服务发现以及标准 HTTP 韧性处理。
/// </summary>
/// <remarks>
/// API 服务在启动时调用 <c>AddServiceDefaults</c> 接入这些统一约定，使 Aspire 仪表板能够观察日志、指标和分布式跟踪，
/// 并让应用内注册的健康检查通过统一的路径对外提供。各扩展方法按启动阶段拆分，返回原构建器或应用实例以便继续链式配置。
/// </remarks>
public static class Extensions
{
    // /health 汇总全部健康检查，/alive 只运行带 live 标签的存活检查；两处路径常量同时供端点映射与跟踪过滤复用。
    private const string HealthEndpointPath = "/health";
    private const string AlivenessEndpointPath = "/alive";

    /// <summary>
    /// 为应用注册 Aspire 的共享默认服务：配置 OpenTelemetry、添加默认健康检查、启用服务发现，
    /// 并为通过 <c>IHttpClientFactory</c> 创建的 HTTP 客户端默认启用标准韧性处理器和服务发现。
    /// </summary>
    /// <typeparam name="TBuilder">宿主应用构建器类型，须实现 <c>IHostApplicationBuilder</c> 以提供配置、日志和服务集合。</typeparam>
    /// <param name="builder">要配置的应用构建器实例，其服务和日志等配置会被就地补充。</param>
    /// <returns>传入的 <paramref name="builder"/> 本身，便于在启动代码中继续链式调用。</returns>
    /// <remarks>
    /// 此方法是 API 接入 Aspire 默认能力的总入口。它本身不注册具体业务数据库或自定义检查，
    /// 而是先调用 <c>ConfigureOpenTelemetry</c> 和 <c>AddDefaultHealthChecks</c> 并注册服务发现所需服务，
    /// 再通过 <c>ConfigureHttpClientDefaults</c> 把标准韧性处理器与服务发现处理器加入所有 HTTP 客户端的默认管道。
    /// </remarks>
    public static TBuilder AddServiceDefaults<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.ConfigureOpenTelemetry();
        builder.AddDefaultHealthChecks();
        builder.Services.AddServiceDiscovery();

        builder.Services.ConfigureHttpClientDefaults(http =>
        {
            // 为所有由 IHttpClientFactory 创建的客户端默认套用标准韧性管道，
            // 集中提供限流、总超时、重试、熔断和单次尝试超时等瞬时故障保护策略，无需逐个客户端重复配置。
            http.AddStandardResilienceHandler();

            // 为每个客户端启用服务发现处理器，使逻辑服务名能够解析成 Aspire 编排注入的实际服务端点。
            http.AddServiceDiscovery();
        });

        return builder;
    }

    /// <summary>
    /// 配置 OpenTelemetry 的日志、指标和分布式跟踪，并在配置了 OTLP 端点时启用 OTLP 导出。
    /// </summary>
    /// <typeparam name="TBuilder">宿主应用构建器类型，须提供日志配置、服务集合、环境和配置。</typeparam>
    /// <param name="builder">要追加可观测性配置的应用构建器实例。</param>
    /// <returns>传入的 <paramref name="builder"/> 本身，便于继续链式配置。</returns>
    /// <remarks>
    /// 日志保留格式化后的消息文本和日志作用域，便于在仪表板中查看请求范围等上下文；
    /// 指标采集 ASP.NET Core 服务器请求、HTTP 客户端出站调用以及运行时资源；
    /// 跟踪监听以应用环境名命名的 <c>ActivitySource</c>，并采集入站 ASP.NET Core 请求与出站 HTTP 调用。
    /// 入站跟踪的过滤器会跳过路径以 <c>/health</c> 或 <c>/alive</c> 开头的健康检查请求，避免探测流量产生大量噪声跟踪。
    /// 导出器是否启用由 <c>AddOpenTelemetryExporters</c> 根据配置决定，本方法不硬编码任何后端地址。
    /// </remarks>
    public static TBuilder ConfigureOpenTelemetry<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.Logging.AddOpenTelemetry(logging =>
        {
            // 在日志记录中附带格式化消息和作用域信息，让导出后的日志保留模板渲染结果与请求级上下文。
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
        });

        builder.Services.AddOpenTelemetry()
            .WithMetrics(metrics =>
            {
                // 指标覆盖 ASP.NET Core 入站请求、HttpClient 出站依赖调用和 .NET 运行时状态，供仪表板统一观察。
                metrics.AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation();
            })
            .WithTracing(tracing =>
            {
                // 监听应用自身创建的自定义 ActivitySource；其名称取自宿主环境中的应用名。
                tracing.AddSource(builder.Environment.ApplicationName)
                    .AddAspNetCoreInstrumentation(tracing =>
                        // 过滤入站健康检查请求（包括其子路径）：仅健康检查不生成 ASP.NET Core 服务器跟踪，减少探测噪声。
                        tracing.Filter = context =>
                            !context.Request.Path.StartsWithSegments(HealthEndpointPath)
                            && !context.Request.Path.StartsWithSegments(AlivenessEndpointPath))
                    .AddHttpClientInstrumentation();
            });

        // 将导出器的注册拆到独立步骤：只有部署环境明确提供 OTLP 端点时才向外发送遥测数据。
        builder.AddOpenTelemetryExporters();

        return builder;
    }

    /// <summary>
    /// 检查配置中的 <c>OTEL_EXPORTER_OTLP_ENDPOINT</c>，仅当存在非空白的端点值时注册 OTLP 导出器。
    /// </summary>
    /// <typeparam name="TBuilder">宿主应用构建器类型，须提供配置和服务集合。</typeparam>
    /// <param name="builder">要读取配置并按需注册导出器的应用构建器实例。</param>
    /// <returns>传入的 <paramref name="builder"/> 本身，便于继续链式配置。</returns>
    /// <remarks>
    /// 未设置该配置项、设置为空字符串或仅包含空白字符时均不启用导出，遥测仍可在进程内被采集但不会被主动推送；
    /// 当配置了有效的 OTLP 端点时，通过 <c>UseOtlpExporter</c> 按 OpenTelemetry 标准环境变量约定把遥测导出到该端点。
    /// 在 Aspire 本地编排中，该变量通常由编排层注入，因此无需在源码中写入 Collector 地址或任何凭据。
    /// </remarks>
    private static TBuilder AddOpenTelemetryExporters<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        // 配置缺失或只有空白时视为未配置导出目标，避免向空地址发起无意义的 OTLP 导出。
        var useOtlpExporter = !string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]);

        if (useOtlpExporter)
        {
            // 仅在明确配置了 OTLP 端点后追加 OpenTelemetry 构建器，为前面已注册的日志、指标与跟踪信号启用 OTLP 导出器。
            builder.Services.AddOpenTelemetry().UseOtlpExporter();
        }

        return builder;
    }

    /// <summary>
    /// 向健康检查服务注册名为 <c>self</c>、标记为 <c>live</c> 的默认存活检查。
    /// </summary>
    /// <typeparam name="TBuilder">宿主应用构建器类型，须提供可追加健康检查的服务集合。</typeparam>
    /// <param name="builder">要注册默认健康检查的应用构建器实例。</param>
    /// <returns>传入的 <paramref name="builder"/> 本身，便于继续链式配置。</returns>
    /// <remarks>
    /// <c>self</c> 的回调始终返回 <c>Healthy</c>：它只表示应用进程能够执行健康检查回调、具备基本响应能力，
    /// 并不探测数据库或其他下游依赖。附加的 <c>live</c> 标签使该检查被 <c>/alive</c> 的存活谓词选中；
    /// 业务项目随后注册的数据库就绪检查不带该标签，因而只参与 <c>/health</c> 的汇总结论。
    /// </remarks>
    public static TBuilder AddDefaultHealthChecks<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.Services.AddHealthChecks()
            // 注册进程级存活检查 self：只要回调能执行就返回 Healthy，并打上 live 标签供 /alive 按标签筛选。
            // 它不验证数据库等下游依赖，因此不会因外部服务短暂不可用而让存活探测失败。
            .AddCheck("self", () => HealthCheckResult.Healthy(), ["live"]);

        return builder;
    }

    /// <summary>
    /// 仅在 Development 环境映射默认健康检查端点：<c>/health</c> 执行全部检查，<c>/alive</c> 只执行带 <c>live</c> 标签的检查。
    /// </summary>
    /// <param name="app">已配置中间件的 ASP.NET Core Web 应用实例。</param>
    /// <returns>传入的 <paramref name="app"/> 本身，便于在请求管道配置中继续链式调用。</returns>
    /// <remarks>
    /// <c>/health</c> 未设置谓词，会汇总包括 <c>self</c> 和数据库在内的所有已注册检查，用于判断 API 是否具备处理依赖数据库请求的就绪状态；
    /// <c>/alive</c> 通过 <c>Predicate</c> 只保留带 <c>live</c> 标签的检查（本类默认注册的 <c>self</c>），用于判断进程是否存活，
    /// 这样数据库故障不会被误判为进程死亡而触发不必要的重启。
    /// 健康端点只在 Development 暴露，因为它们会透露依赖组件和应用状态等内部信息；其他环境不会映射这两个路径，生产环境需按自身安全策略另行决定是否暴露。
    /// </remarks>
    public static WebApplication MapDefaultEndpoints(this WebApplication app)
    {
        // 健康检查端点只查看应用与依赖状态，可能泄露内部基础设施信息，因此只在 Development 环境映射；
        // 其他环境不注册对应路由，方法仍返回原 app。
        if (app.Environment.IsDevelopment())
        {
            // /health 未限定 Predicate，会执行全部已注册检查（self 以及业务代码追加的数据库检查等），
            // 只有这些检查全部通过才视为 API 已就绪、可正常服务需要依赖的请求。
            app.MapHealthChecks(HealthEndpointPath);

            // /alive 只运行 Predicate 选中的带 live 标签的检查（默认即始终健康的 self），
            // 因此数据库等非 live 依赖异常不会使存活探测失败。
            app.MapHealthChecks(AlivenessEndpointPath, new HealthCheckOptions
            {
                Predicate = r => r.Tags.Contains("live")
            });
        }

        return app;
    }
}
