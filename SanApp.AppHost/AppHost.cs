var builder = DistributedApplication.CreateBuilder(args);

var postgres = builder.AddPostgres("postgres")
    .WithDataVolume();
var database = postgres.AddDatabase("sanapp");
var migrationGate = postgres.AddDatabase("sanapp-migration-gate");

builder.AddDotnetProject("web", "../SanApp.Web/SanApp.Web.csproj")
    .WithReference(database)
    .WithReference(migrationGate)
    .WaitFor(database)
    .WaitFor(migrationGate);

builder.Build().Run();
