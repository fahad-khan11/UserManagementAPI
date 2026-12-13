# User Management API (ASP.NET Core)
A RESTful User Management API built with ASP.NET Core Minimal APIs.

## Features Implemented
- **CRUD Endpoints (`/users`)**: `GET`, `POST`, `PUT`, and `DELETE` operations backed by a thread-safe `ConcurrentDictionary` with synchronized write checks.
- **Input Validation**: Data annotations (`[Required]`, `[EmailAddress]`, `[MinLength]`), input trimming, and duplicate email checks on both creation and updates.
- **Custom Middleware Pipeline**:
  1. **Error Handling Middleware**: Catches unhandled exceptions and returns JSON error responses.
  2. **Authentication Middleware**: Validates the `X-Api-Key` header (`TechHiveSecretKey123` by default, configurable via `appsettings.json`).
  3. **Logging Middleware**: Logs HTTP method, request path, status code, and execution duration.
- **Swagger / OpenAPI**: Configured with `X-Api-Key` header support in Swagger UI (`/swagger`).
- **Debugging & Refinement**: Used Microsoft Copilot to identify and resolve thread-safety issues, validation edge cases, and middleware ordering.

## Project Structure
- `Program.cs` — Minimal API endpoints, middleware pipeline, validation, and models.
- `UserManagementAPI.csproj` — .NET 8 Web SDK project file with `Swashbuckle.AspNetCore`.
- `appsettings.json` / `appsettings.Development.json` — Application configuration and logging settings.
- `Properties/launchSettings.json` — Local development launch profiles.
- `UserManagementAPI.http` — Sample HTTP requests for testing all endpoints.

## Running Locally
```bash
dotnet restore
dotnet run
```
Then open `http://localhost:5155/swagger` in your browser and authorize with `X-Api-Key: TechHiveSecretKey123`.

## API Endpoints
| Method | Route | Description |
| :--- | :--- | :--- |
| `GET` | `/users` | List all users |
| `GET` | `/users/{id}` | Get a user by ID |
| `POST` | `/users` | Create a new user |
| `PUT` | `/users/{id}` | Update an existing user |
| `DELETE` | `/users/{id}` | Delete a user |
