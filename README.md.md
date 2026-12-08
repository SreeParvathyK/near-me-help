# near-me-help
Local Service API Service

## EF Core design-time configuration

The design-time context reads `ConnectionStrings:NeonDirect` from the API project's
User Secrets. Store an Npgsql key-value connection string there before using EF
Core tools. The runtime API continues to use `ConnectionStrings:NeonPooled`.

Run EF Core tools with Infrastructure as the project and Api as the startup
project, for example:

```powershell
dotnet ef dbcontext info --project .\src\Infrastructure --startup-project .\src\Api
```
