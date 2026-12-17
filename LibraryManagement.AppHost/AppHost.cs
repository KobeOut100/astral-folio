// -----------------------------------------------------------------------------
// LibraryManagement.AppHost —— Aspire 编排入口（顶级语句文件，不声明类型）
//
// 整体意图：由 AppHost 在开发环境中统一声明并启动基础设施与业务项目——
//   1. 启动 PostgreSQL 容器并通过命名卷持久化数据，再声明逻辑数据库 librarydb；
//   2. 按 HTTP 启动配置（http profile）启动 LibraryManagement.Api 项目；
//   3. 通过 WithReference 把数据库连接信息以配置/连接串的形式注入 API；
//   4. 通过 WaitFor 让 API 等数据库资源就绪后再启动，并用 /health 做 HTTP 健康探测；
//   5. 标记 API 的外部 HTTP 端点，便于 Aspire 仪表板展示和对外暴露。
// 本文件只负责编排描述，不直接打开数据库连接，也不承载 API 的业务逻辑。
// -----------------------------------------------------------------------------
// 创建 Aspire 分布式应用构建器，args 可接收编排层传入的命令行参数；
// 后续的资源声明都注册到该 builder，最终由 Build().Run() 启动整个资源图。
var builder = DistributedApplication.CreateBuilder(args);

// 声明名为 postgres 的 PostgreSQL 容器资源；WithDataVolume 挂载命名数据卷，
// 使容器重建/重启后数据库数据仍保留在卷中，而不是随容器层丢失。
// 这里使用的卷名为 librarymanagement-postgres-data，由 Aspire 负责创建和管理。
var postgres = builder.AddPostgres("postgres")
    .WithDataVolume("librarymanagement-postgres-data");

// 在 PostgreSQL 资源上声明逻辑数据库 librarydb；它依赖上面的 postgres 容器，
// 后续被 API 引用后，Aspire 会向 API 注入对应的连接串（API 中通过 LibraryDb 名称读取）。
var libraryDb = postgres.AddDatabase("librarydb");

// 把业务 API 作为 .NET 项目资源注册到编排中，资源名为 api，指向同仓库下的 API 项目文件。
// options.LaunchProfileName = "http" 选择 API 的 http 启动配置（本地 HTTP 地址，Development 环境），
// 使其启动时能够映射默认健康检查端点 /health。
builder.AddDotnetProject("api", "../LibraryManagement.Api/LibraryManagement.Api.csproj", options =>
    {
        options.LaunchProfileName = "http";
    })
    // WithReference 把 libraryDb 的引用传给 API：编排层据此注入连接串/服务发现配置，
    // API 无需硬编码数据库主机与端口；不直接改变数据库资源本身。
    .WithReference(libraryDb)
    // WaitFor 让 API 在编排启动顺序上等待 librarydb 资源就绪后再启动，减少应用过早启动导致的连接失败；
    // 它只表达启动依赖，不等同于数据库健康检查或业务重试逻辑。
    .WaitFor(libraryDb)
    // 为 API 的资源端点附加 /health 的 HTTP 健康探测；该路径由 API 在 Development 环境映射，
    // 汇总 self 与数据库等全部已注册检查，数据库不可用时会被判定为不健康。
    .WithHttpHealthCheck("/health")
    // 声明 API 的 HTTP 端点属于对外暴露的外部端点，供 Aspire 仪表板及编排/发布场景识别和展示。
    .WithExternalHttpEndpoints();

// 构建资源模型并运行整个分布式应用：按依赖关系启动 PostgreSQL 容器、等待数据库就绪，
// 再启动 API 并持续监控其健康状态；此调用会阻塞直到应用被停止。
builder.Build().Run();
