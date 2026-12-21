# Astral Folio · 星卷图书馆

Astral Folio 是一个以「在书页与星辰之间」为视觉主题的全栈图书馆应用：后端使用 ASP.NET Core Web API、EF Core、PostgreSQL 与 Aspire 编排；前端使用 Nuxt 4、Three.js 与 Motion，通过真实的馆藏、认证和借阅接口提供读者与馆员工作台。

> 项目最初基于 Krystyna 的课程 **“Building ASP.NET Core REST APIs with an AI-Powered Workflow”**：https://www.udemy.com/course/building-aspnet-core-rest-apis-with-an-ai-powered-workflow/?referralCode=8D1EA00CE1E87A506724

## Highlights

- **星辰主题界面**：响应式 Nuxt 4 单页应用，以深色星空与暖色纸张构成编辑式排版。
- **真实三维模型**：Three.js 加载自制的悬浮古籍、星轨与沙漏模型，并支持交互旋转。
- **Motion 动效**：章节入场、滚动联动与数字滚动，同时兼容 `prefers-reduced-motion`。
- **完整业务闭环**：馆藏搜索、分类筛选与排序，读者证注册与登录，读者借阅手账，以及馆员借阅登记与归还确认。

## Running with Aspire

The solution includes an [Aspire](https://aspire.dev) AppHost (`LibraryManagement.AppHost`) that orchestrates the API together with its PostgreSQL database.

### Prerequisites

- .NET 10 SDK
- Aspire CLI 17.x (`aspire --version`)
- Node.js 24.x 与 npm
- Docker Desktop or another Docker-compatible container runtime

### Start the solution

From the repository root, run:

```bash
aspire run
```

The Aspire CLI locates the AppHost through `aspire.config.json` and opens the dashboard at https://localhost:17000.

### Orchestrated resources

| Resource | Description |
| --- | --- |
| `postgres` | PostgreSQL container with a named data volume (`librarymanagement-postgres-data`) and a dynamically assigned host port. |
| `librarydb` | Database created by Aspire on the `postgres` server. |
| `api` | `LibraryManagement.Api`, started after `librarydb` is ready. It receives the `LibraryDb` connection string through `WithReference`, so the local PostgreSQL settings in `appsettings.Development.json` are not used under Aspire. |
| `web` | `LibraryManagement.Web`, a Nuxt 4 frontend started after `api` is ready. Aspire assigns its HTTP port dynamically, passes it through `PORT`, and injects the real API address through `NUXT_API_BASE`; the Nuxt server proxy forwards `/api` requests to the API. |

- API: http://localhost:5232
- Scalar API reference: http://localhost:5232/scalar/v1
- OpenAPI document: http://localhost:5232/openapi/v1.json
- Readiness check: http://localhost:5232/health (includes the `librarydb` database check)
- Liveness check: http://localhost:5232/alive
- Web UI: open the `web` resource endpoint shown in the Aspire dashboard (its port is allocated dynamically).

The frontend can also be run standalone while the API is available on http://localhost:5232:

```bash
cd LibraryManagement.Web
npm install
npm run dev
```

In Development, the API applies pending EF Core migrations and seeds the sample data at startup. Both operations are idempotent. The seeded librarian account is `admin@library.com` / `Admin123!`.

### Stop the solution

```bash
aspire stop
```

Stopping removes the containers but keeps the data volume. To start from an empty database, stop the AppHost and remove the volume with `docker volume rm librarymanagement-postgres-data`.

The JWT signing key in `appsettings.Development.json` is a local development placeholder. Override it with user secrets or the `JwtSettings__Key` environment variable outside local development.

## FAQ:

### Q1: How do I download the files?
A: If you're not familiar with Git and just want to download the entire solution, click the green button saying "Code", and then select "Download ZIP". If you know some Git, just clone this repository to your machine.

### Q2: How do I open those files?
A: Simply open the LibraryManagement.Api.slnx file in Visual Studio 2026 or VS Code.

### Q3: Which version of the code should I download?
A: This repository contains the **final version** of the code, as it looks at the end of the course. If you are in the middle of the course, it is better to use the code from the section you are currently working on. At the end of each section, you will find a link to the source code that shows the project exactly as it looks after that section.

Keep in mind that the final version requires more setup than the early ones. For example, it needs a running PostgreSQL database, which the code from the first sections does not use at all.

### Q4: How do I run the API?
A: In Visual Studio, right-click the LibraryManagement.Api project, select "Set as startup project", and click "Run" in the top menu. In VS Code or the terminal, go to the LibraryManagement.Api folder and run `dotnet run`. Once the API is running, you can test it with Swagger in the browser or with Postman.

### Q5: What do I need to run the API?
A: You need the .NET 10 SDK and a running PostgreSQL server. Before running the API, check the connection string in the appsettings.json file and adjust it to your local PostgreSQL setup (host, port, username, and password).

### Q6: Do I need to use AI tools to follow the course?
A: No. AI tools are optional in this course. All the code in this repository works the same no matter if you write it by hand or with the help of an AI assistant.
