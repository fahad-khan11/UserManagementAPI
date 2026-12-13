# User Management API (ASP.NET Core)
A RESTful User Management API built with ASP.NET Core Minimal APIs.

## Features Implemented
- **CRUD Endpoints (`/users`)**: `GET`, `POST`, `PUT`, and `DELETE` operations backed by a thread-safe `ConcurrentDictionary`.
- **Input Validation**: Data annotations (`[Required]`, `[EmailAddress]`, `[MinLength]`) and duplicate email checks.
- **Custom Middleware Pipeline**:
  1. **Error Handling Middleware**: Catches unhandled exceptions and returns JSON error responses.
  2. **Authentication Middleware**: Validates the `X-Api-Key` header (`TechHiveSecretKey123`).
  3. **Logging Middleware**: Logs HTTP method, request path, status code, and execution duration.
- **Debugging & Refinement**: Used Microsoft Copilot to identify and resolve thread-safety issues, validation edge cases, and middleware ordering.
