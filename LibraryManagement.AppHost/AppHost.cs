var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithDataVolume("librarymanagement-postgres-data");

var libraryDb = postgres.AddDatabase("librarydb");

builder.AddDotnetProject("api", "../LibraryManagement.Api/LibraryManagement.Api.csproj", options =>
    {
        options.LaunchProfileName = "http";
    })
    .WithReference(libraryDb)
    .WaitFor(libraryDb)
    .WithHttpHealthCheck("/health")
    .WithExternalHttpEndpoints();

builder.Build().Run();
