# Building ASP.NET Core REST APIs with an AI-Powered Workflow

Hello!

My name is Krystyna. Welcome to my GitHub.

This repository is part of my **"Building ASP.NET Core REST APIs with an AI-Powered Workflow"** course, which you can find under this link: https://www.udemy.com/course/building-aspnet-core-rest-apis-with-an-ai-powered-workflow/?referralCode=8D1EA00CE1E87A506724

## Running with Aspire

The solution includes an [Aspire](https://aspire.dev) AppHost (`LibraryManagement.AppHost`) that orchestrates the API together with its PostgreSQL database.

### Prerequisites

- .NET 10 SDK
- Aspire CLI 17.x (`aspire --version`)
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

- API: http://localhost:5232
- Scalar API reference: http://localhost:5232/scalar/v1
- OpenAPI document: http://localhost:5232/openapi/v1.json
- Readiness check: http://localhost:5232/health (includes the `librarydb` database check)
- Liveness check: http://localhost:5232/alive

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
