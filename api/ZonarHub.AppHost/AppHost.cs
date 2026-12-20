var builder = DistributedApplication.CreateBuilder(args);

// Local PostgreSQL container; the API receives it as ConnectionStrings__ZonarHub (Persistence:Provider=PostgreSql).
var database = builder.AddPostgres("postgres")
    .WithDataVolume()
    .AddDatabase("ZonarHub", databaseName: "zonarhub");

var apiService = builder.AddProject<Projects.ZonarHub_ApiService>("apiservice")
    .WithHttpHealthCheck("/health")
    .WithReference(database)
    .WaitFor(database);

builder.AddProject<Projects.ZonarHub_Web>("webfrontend")
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health")
    .WithReference(apiService)
    .WaitFor(apiService);

builder.Build().Run();
