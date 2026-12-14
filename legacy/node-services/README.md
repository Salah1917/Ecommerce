# Archived Node.js services

These files were moved out of `src/` during Phase 0 of the .NET 10 migration so the
new ASP.NET Core implementations can grow without destroying the reference behavior.

| Archived Node service | Original path | ASP.NET Core replacement |
|---|---|---|
| API Gateway | `src/ApiGateway` | `src/ApiGateway` (YARP, Phase 6) |
| Cart Service | `src/Services/CartService` | `src/Services/CartService/src/CartService.Api.csproj` |
| Search Service | `src/Services/SearchService` | `src/Services/SearchService/src/SearchService.Api.csproj` |
| Media Service | `src/Services/MediaService` | `src/Services/MediaService/src/MediaService.Api.csproj` |
| Notification Service | `src/Services/NotificationService` | `src/Services/NotificationService/src/NotificationService.Api.csproj` |

Rules:

- Do **not** build or deploy anything under `legacy/`.
- Use these files only to check parity for routes, Redis keys, event payloads, and
  storage layout while the .NET services are implemented.
- Delete this directory only after the .NET services pass their smoke tests and the
  corresponding compose/CI entries have been replaced.
