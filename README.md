<h1 align="center">✦ Astral Folio · 星卷图书馆</h1>

<p align="center"><strong>在书页与星辰之间，读见更大的世界。</strong></p>

<p align="center">一座把纸本馆藏、借阅流转与三维星图装进同一页的全栈图书馆。</p>

<p align="center">
  <a href="https://dotnet.microsoft.com/"><img src="https://img.shields.io/badge/.NET-10-512BD4?style=flat-square" alt=".NET 10"></a>
  <a href="https://aspire.dev/"><img src="https://img.shields.io/badge/.NET%20Aspire-17-7C3AED?style=flat-square" alt=".NET Aspire 17"></a>
  <a href="https://www.postgresql.org/"><img src="https://img.shields.io/badge/PostgreSQL-Database-4169E1?style=flat-square" alt="PostgreSQL"></a>
  <a href="https://nuxt.com/"><img src="https://img.shields.io/badge/Nuxt-4-00DC82?style=flat-square" alt="Nuxt 4"></a>
  <a href="https://vuejs.org/"><img src="https://img.shields.io/badge/Vue-3-4FC08D?style=flat-square" alt="Vue 3"></a>
  <a href="https://threejs.org/"><img src="https://img.shields.io/badge/Three.js-r187-0B1220?style=flat-square" alt="Three.js r187"></a>
</p>

<p align="center">
  <img src="docs/media/hero.webp" width="100%" alt="Astral Folio 星卷图书馆首页：深色星空中，一座由 Three.js 渲染的金色星轨环绕着悬浮古籍，左侧是主标题“在书页与星辰之间，读见更大的世界”。">
</p>

<p align="center"><sub>星卷仪 · The Astral Codex —— 由 Three.js 实时驱动的交互式三维馆藏装置，随光标移动轻转。</sub></p>

## 关于 Astral Folio

**Astral Folio（星卷图书馆）** 是一个以「星图与纸本」为视觉母题的图书馆全栈应用。它不止是一套借还书 CRUD：馆藏目录里的每一本立体书封、读者手账里的每一条借阅记录、馆员工作台里的每一次库存变化，都来自真实的 ASP.NET Core API 与 PostgreSQL 数据库。

项目用 **.NET Aspire** 把 PostgreSQL、Web API 与 Nuxt 4 前端编排为一个可观测的分布式应用；界面使用 **Nuxt 4 + Vue 3 + Motion for Vue + Three.js** 构建，将入场编排、滚动联动与程序化三维场景融入完整业务流程，同时照顾响应式布局、键盘操作与 `prefers-reduced-motion`。

## 🎞️ 实际运行动效

<p align="center">
  <img src="docs/media/tour.gif" width="100%" alt="Astral Folio 实际运行录屏：光标掠过首页的星卷仪；点击“探索馆藏”平滑滚动到暖色馆藏目录；在搜索框输入 Pride 筛选出《Pride and Prejudice》；清除筛选恢复全部馆藏；随后滚入深色展区，光标牵引三维时间沙漏。">
</p>

<p align="center"><sub>由真实运行页面录制：首页 → 探索馆藏 → 实时搜索 <code>Pride</code> → 清除筛选 → 时间沙漏展区。</sub></p>

> 动效不是后期合成的界面演示：按钮、搜索、库存与转场均为实际页面交互。为便于在 README 中加载，录屏压缩为 960 × 600、12 fps 的 GIF（约 7.8 MB）。

## 🖼️ 界面导览

### 01 · 实时馆藏，在万卷书海里找到你的星座

<p align="center">
  <img src="docs/media/collection.webp" width="100%" alt="暖纸色馆藏目录：标题“在万卷书海里，找到属于你的星座。”，下方有搜索框、排序、分类筛选，以及 1984、Pride and Prejudice、The Lord of the Rings 等立体书封。">
</p>

暖纸色目录与首页的深空形成编辑式对照。可以按书名搜索、按分类筛选、按「星序推荐 / 书名 A–Z / 可借优先」排序；**在架册数直接来自数据库实时状态**，每本书的封面配色由馆藏编号稳定生成，让同一本书在目录与借阅记录中拥有一致的视觉身份。

### 02 · 让每一本书，继续它的旅程

<p align="center">
  <img src="docs/media/journey.webp" width="100%" alt="深色借阅流转展区：左侧是金色环绕的三维时间沙漏，右侧标题“让每一本书，继续它的旅程。”以及 DISCOVER、BORROW、RETURN 三步说明。">
</p>

借阅不再只是表单，而是一段有起承转合的旅程：**DISCOVER → BORROW → RETURN**。左侧的金色时间沙漏同样由 Three.js 程序化构建，随指针轻微倾斜；登记借出会扣减在架副本，办理归还后册数立即恢复，逾期状态按服务器日期计算，让每次流转都有迹可循。

### 03 · 读者手账：从一本好书到下一段阅读旅程

<p align="center">
  <img src="docs/media/reader-desk.webp" width="100%" alt="读者服务页面：登录后的 Lin Yue 拥有读者证 AF-0002；右侧我的借阅面板显示未归还 02、已逾期 01、已归还 00，以及《The Lord of the Rings》与《A Farewell to Arms》的应还日期和逾期提示。">
</p>

登录读者账户后即可进入「读者服务」：左侧生成读者证，右侧汇总未归还、已逾期、已归还三项统计，并逐条列出借阅日期、应还日期与当前状态。《A Farewell to Arms》已逾期 9 天——这类提醒由后端借阅数据实时推导，而非写死在界面里。

### 04 · 馆员工作台：让每个去向都清晰可循

<p align="center">
  <img src="docs/media/librarian-desk.webp" width="100%" alt="馆员工作台借阅流转页面：顶部显示借阅中 01、已逾期 01、已归还 01、注册读者 02，下方流转台账列出读者、馆藏、借阅日期、应还日期、状态与办理归还按钮。">
</p>

馆员通过同一入口进入工作台，在「借阅登记」与「借阅流转」之间切换：选择读者、馆藏和借期即可完成登记；台账支持按借阅中、已逾期、已归还筛选并办理归还，顶部统计与目录库存随之同步刷新。角色边界由后端 JWT 授权保护，而不是只靠隐藏按钮。

### 05 · 响应式：把同一片星空收进小屏

<p align="center">
  <img src="docs/media/mobile.webp" width="300" alt="390 × 844 的手机端首页：折叠为图标菜单、单列大标题“在书页与星辰之间，读见更大的世界。”、两枚按钮、三条亮点，以及底部露出的三维星轨书封。">
</p>

<p align="center"><sub>390 × 844 · 移动端首页</sub></p>

从桌面到手机，排版会从双栏编辑布局折叠为单列叙事：导航收入菜单，标题、主按钮、馆藏亮点与三维场景保持清晰层级。字体通过 `@fontsource-variable` 自托管，离线环境也能维持中文宋体与西文衬线字体的质感；交互动效会在 `prefers-reduced-motion` 下降级，WebGL 不可用时展示降级画面。

> 截图与 GIF 均取自本地开发环境。界面中的 **Lin Yue、Aster QA** 及对应借阅记录为演示数据；全新数据库首次启动只包含种子馆藏与馆员账户。

## 🏗️ 系统架构

```mermaid
flowchart LR
    browser["浏览器<br/>桌面端 / 移动端"]
    subgraph aspire["Aspire AppHost 编排"]
        direction LR
        web["web · Nuxt 4<br/>Vue 3 / Motion / Three.js"]
        api["api · ASP.NET Core<br/>JWT / EF Core"]
        db[("librarydb<br/>PostgreSQL")]
    end
    browser --> web
    web -->|/api 反向代理| api
    api -->|EF Core / Npgsql| db
```

浏览器只需访问 `web` 的入口：Nuxt 服务端会把 `/api` 请求代理到 Aspire 注入的 `NUXT_API_BASE`，再由 API 访问 `librarydb`。这样前后端在同一来源下协作，也无需在浏览器中暴露数据库或内部服务地址。

| 编排资源 | 职责 |
| --- | --- |
| `postgres` | PostgreSQL 容器，使用命名卷 `librarymanagement-postgres-data` 持久化数据，主机端口动态分配。 |
| `librarydb` | 由 Aspire 创建的逻辑数据库，通过 `WithReference` 将连接信息注入 API。 |
| `api` | .NET 10 Web API，等待 `librarydb` 就绪后启动；带 `/health` 健康检查与外部 HTTP 端点。 |
| `web` | Nuxt 4 应用，等待 `api` 就绪后启动；`PORT` 与 `NUXT_API_BASE` 由 Aspire 注入，发布时以 Nitro 产物运行。 |

## 🛠️ 技术栈

| 层面 | 关键技术 |
| --- | --- |
| 编排与运维 | .NET Aspire 17、AppHost、ServiceDefaults、PostgreSQL 容器与数据卷、服务发现、健康检查 |
| 后端 | .NET 10、ASP.NET Core Web API、EF Core 10 + Npgsql、ASP.NET Core Identity、JWT Bearer |
| 业务与 API 质量 | FluentValidation、ErrorOr、Riok.Mapperly、Scalar OpenAPI 文档、开发环境幂等迁移与播种 |
| 前端 | Nuxt 4.7、Vue 3.5、TypeScript、Motion for Vue（`motion-v` 2.14）、Three.js r187 |
| 界面实现 | 自托管可变字体（Cormorant Garamond、Manrope、Noto Serif/Sans SC）、CSS 设计令牌、响应式布局、SVG 图标 |
| 测试 | NUnit 单元测试 + `WebApplicationFactory` / EF InMemory 集成测试 |

### 实现笔记

- **三维场景**：星卷仪与时间沙漏不是外部模型下载，而是在浏览器中由几何体、Canvas 纹理、精灵与灯光程序化搭建；共享的 `threeStage` 工具统一处理 DPR、指针平滑、生命周期与资源释放。
- **动效**：Motion for Vue 负责首屏入场编排与视口内的渐入过渡；滚动、数字与统计更新都有明确的缓动与节奏，并与数据加载状态配合。
- **数据一致性**：借阅登记、归还与副本扣减在 API 中完成；前端在操作成功后静默刷新馆藏和台账，而不是本地伪造状态。
- **认证**：密码使用 ASP.NET Core Identity 哈希存储；馆员写操作由 API 按角色授权。开发环境种子馆员为 `admin@library.com` / `Admin123!`，请勿用于生产。

### 关于读者证的一则说明

当前 JWT 只携带用户标识、邮箱与角色等声明，不包含读者实体主键 `memberId`。因此读者注册成功后，前端会把返回的读者档案与当前浏览器关联保存；**同一浏览器可以自动恢复读者证，清空站点数据或更换设备后则无法仅凭同一邮箱找回这份本地读者证**。这是当前数据模型下的已知限制，也是后续把读者档案纳入令牌或增加服务端查询接口时可以改进的地方。

## 📁 项目结构

```text
.
├── LibraryManagement.AppHost/           # Aspire 编排入口：postgres → librarydb → api → web
├── LibraryManagement.Api/               # ASP.NET Core Web API、领域服务、EF Core、认证
├── LibraryManagement.ServiceDefaults/   # 服务发现、健康检查、遥测等 Aspire 默认配置
├── LibraryManagement.UnitTests/         # NUnit 单元测试
├── LibraryManagement.IntegrationTests/  # WebApplicationFactory + EF InMemory 集成测试
├── LibraryManagement.Web/               # Nuxt 4 前端
│   ├── app/
│   │   ├── components/                  # 首页、目录、登录、读者/馆员工作台、三维组件
│   │   ├── composables/                 # 认证、带令牌请求、Toast
│   │   ├── assets/css/                  # 设计令牌与分层样式
│   │   └── utils/                       # API 客户端、书籍主题、Three.js 舞台
│   ├── nuxt.config.ts                   # 运行时配置与 /api 代理
│   └── package.json
├── docs/media/                          # README 使用的 WebP 截图与 GIF
├── aspire.config.json
└── LibraryManagement.Api.slnx
```

## 🚀 快速开始

### 环境要求

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- .NET Aspire CLI 17.x（`aspire --version`）
- Node.js 24.x 与 npm（满足 `LibraryManagement.Web/package.json` 的 `engines` 约束）
- Docker Desktop 或兼容的 Docker 运行时，并确保启动中

### 一条命令启动全栈

```bash
git clone https://github.com/KobeOut100/astral-folio.git
cd astral-folio
aspire run
```

Aspire CLI 会从 `aspire.config.json` 找到 AppHost，依次启动 PostgreSQL、API 与 Nuxt 前端（首次运行会拉取镜像并安装前端依赖），然后输出 Aspire dashboard 地址。打开仪表板，在资源列表点击 **`web`** 的外部端点即可进入应用；前端端口由 Aspire 动态分配，因此每次启动可能不同。

API 的本地开发地址保持为：

| 地址 | 用途 |
| --- | --- |
| <http://localhost:5232> | API 根地址 |
| <http://localhost:5232/scalar/v1> | Scalar 交互式 API 文档 |
| <http://localhost:5232/openapi/v1.json> | OpenAPI 文档 |
| <http://localhost:5232/health> | 就绪检查（包含数据库健康状态） |
| <http://localhost:5232/alive> | 存活检查 |

在 Development 环境中，API 启动时会幂等执行 EF Core 迁移并播种 5 本英文馆藏、作者、分类及馆员账户。无需预先手工建表：注册入口位于页面右上角的「加入星卷」或首屏的「领取你的读者证」，馆员可使用上文的开发账户登录。

### 只启动前端

保持 API 在 `http://localhost:5232` 运行，然后：

```bash
cd LibraryManagement.Web
npm install
npm run dev
```

默认情况下，Nuxt 的 `/api` 代理指向本地 API；也可通过 `NUXT_API_BASE` 环境变量覆盖。

### 停止与重置

```bash
aspire stop
```

停止编排会移除容器但保留命名卷。若希望从空数据库重新开始，请先停止 AppHost，再执行 `docker volume rm librarymanagement-postgres-data`。

> `LibraryManagement.Api/appsettings.Development.json` 中的 JWT 签名密钥只是本地开发占位值。在非本地环境请改用 user secrets、环境变量（如 `JwtSettings__Key`）或密钥管理服务。

## 🧪 质量检查

```bash
# 后端：NUnit 单元测试 + 集成测试
dotnet test LibraryManagement.Api.slnx

# 前端：类型检查与生产构建
cd LibraryManagement.Web
npm run typecheck
npm run build
```

## 🙏 课程与致谢

项目最初基于 Krystyna 的 Udemy 课程 **“Building ASP.NET Core REST APIs with an AI-Powered Workflow”** 的后端教学项目，随后扩展为拥有独立前端、三维交互、读者/馆员双角色体验与 Aspire 全栈编排的 Astral Folio。

- 课程地址：<https://www.udemy.com/course/building-aspnet-core-rest-apis-with-an-ai-powered-workflow/?referralCode=8D1EA00CE1E87A506724>

<p align="center"><sub>✦ 愿每一次借阅，都成为一段值得归还的故事。 ✦</sub></p>
