using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "User Management API",
        Version = "v1",
        Description = "ASP.NET Core Minimal API for managing TechHive users."
    });

    options.AddSecurityDefinition("ApiKey", new OpenApiSecurityScheme
    {
        Description = "API Key authentication using the X-Api-Key header. Example: \"TechHiveSecretKey123\"",
        Name = "X-Api-Key",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "ApiKeyScheme"
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "ApiKey"
                }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// 1. Global Error Handling Middleware
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (Exception ex)
    {
        var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Unhandled exception while processing {Method} {Path}",
            context.Request.Method,
            context.Request.Path);

        if (!context.Response.HasStarted)
        {
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new
            {
                error = "An unexpected error occurred.",
                details = app.Environment.IsDevelopment() ? ex.Message : null
            });
        }
    }
});

// 2. Authentication Middleware (checks X-Api-Key header)
var validApiKey = app.Configuration["ApiKey"] ?? "TechHiveSecretKey123";
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/swagger"))
    {
        await next();
        return;
    }

    if (!context.Request.Headers.TryGetValue("X-Api-Key", out var extractedKey) ||
        !string.Equals(extractedKey.ToString(), validApiKey, StringComparison.Ordinal))
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new
        {
            error = "Unauthorized. Provide a valid X-Api-Key header."
        });
        return;
    }

    await next();
});

// 3. Request & Response Logging Middleware
app.Use(async (context, next) =>
{
    var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
    var stopwatch = Stopwatch.StartNew();

    await next();

    stopwatch.Stop();
    logger.LogInformation("HTTP {Method} {Path} responded {StatusCode} in {Duration}ms",
        context.Request.Method,
        context.Request.Path,
        context.Response.StatusCode,
        stopwatch.Elapsed.TotalMilliseconds);
});

// Thread-safe user store
var users = new ConcurrentDictionary<int, User>();
users[1] = new User { Id = 1, Name = "Alice Johnson", Email = "alice@techhive.com", Department = "Engineering" };
users[2] = new User { Id = 2, Name = "Bob Smith", Email = "bob@techhive.com", Department = "HR" };
var nextId = 2;
var writeLock = new object();

static UserDto NormalizeDto(UserDto dto) => new()
{
    Name = dto.Name.Trim(),
    Email = dto.Email.Trim(),
    Department = dto.Department.Trim()
};

static List<string> ValidateUser(UserDto dto)
{
    var results = new List<ValidationResult>();
    var context = new ValidationContext(dto);
    Validator.TryValidateObject(dto, context, results, validateAllProperties: true);
    return results.Select(r => r.ErrorMessage ?? "Validation error").ToList();
}

// CRUD Endpoints
app.MapGet("/users", () => Results.Ok(users.Values.OrderBy(u => u.Id)))
    .WithName("GetAllUsers");

app.MapGet("/users/{id:int}", (int id) =>
    users.TryGetValue(id, out var user)
        ? Results.Ok(user)
        : Results.NotFound(new { error = $"User with ID {id} not found." }))
    .WithName("GetUserById");

app.MapPost("/users", (UserDto dto) =>
{
    var normalized = NormalizeDto(dto);
    var errors = ValidateUser(normalized);
    if (errors.Count > 0)
    {
        return Results.BadRequest(new { errors });
    }

    lock (writeLock)
    {
        if (users.Values.Any(u => u.Email.Equals(normalized.Email, StringComparison.OrdinalIgnoreCase)))
        {
            return Results.Conflict(new { error = "A user with this email already exists." });
        }

        var id = Interlocked.Increment(ref nextId);
        var user = new User
        {
            Id = id,
            Name = normalized.Name,
            Email = normalized.Email,
            Department = normalized.Department
        };
        users[id] = user;
        return Results.Created($"/users/{id}", user);
    }
})
    .WithName("CreateUser");

app.MapPut("/users/{id:int}", (int id, UserDto dto) =>
{
    var normalized = NormalizeDto(dto);
    var errors = ValidateUser(normalized);
    if (errors.Count > 0)
    {
        return Results.BadRequest(new { errors });
    }

    lock (writeLock)
    {
        if (!users.ContainsKey(id))
        {
            return Results.NotFound(new { error = $"User with ID {id} not found." });
        }

        if (users.Values.Any(u => u.Id != id && u.Email.Equals(normalized.Email, StringComparison.OrdinalIgnoreCase)))
        {
            return Results.Conflict(new { error = "A user with this email already exists." });
        }

        var updatedUser = new User
        {
            Id = id,
            Name = normalized.Name,
            Email = normalized.Email,
            Department = normalized.Department
        };
        users[id] = updatedUser;
        return Results.Ok(updatedUser);
    }
})
    .WithName("UpdateUser");

app.MapDelete("/users/{id:int}", (int id) =>
    users.TryRemove(id, out _)
        ? Results.NoContent()
        : Results.NotFound(new { error = $"User with ID {id} not found." }))
    .WithName("DeleteUser");

app.Run();

public class User
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
}

public class UserDto
{
    [Required(ErrorMessage = "Name is required.")]
    [MinLength(2, ErrorMessage = "Name must be at least 2 characters.")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Invalid email format.")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Department is required.")]
    public string Department { get; set; } = string.Empty;
}
