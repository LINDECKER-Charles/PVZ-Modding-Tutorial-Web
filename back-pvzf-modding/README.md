# back-pvzf-modding

ASP.NET Core API (.NET 10) of [Fusion Docs](../README.md): accounts and authentication, tutorials, forum, messaging, notifications (SignalR), moderation and administration, donations, search, i18n, the MCP server and application backups. PostgreSQL through EF Core 10 and Npgsql.

The project file keeps its historical name (`back-boiler-auth.csproj`, root namespace `BoilerplateJWT`): the API grew out of a JWT authentication template.

## Run

```powershell
# Development configuration: appsettings.Development.json, or environment variables
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project back-boiler-auth.csproj   # http://localhost:5050
```

Inside the Docker stack the same image runs the one-shot migration (`dotnet back-boiler-auth.dll migrate`) and the API, configured by environment variables only.

## Documentation

- [Backend architecture](../docs/architecture/backend.md): layers, middleware pipeline, auth, services
- [API reference](../docs/architecture/reference-api.md) and [data model](../docs/architecture/modele-de-donnees.md)
- [Configuration](../docs/demarrage/configuration.md) and [environment variables](../docs/demarrage/variables-environnement.md)
- Tests: `back-pvzf-modding.Tests/` (xUnit), run with `..\test.ps1` ([testing handbook](../docs/qualite/tests.md))
