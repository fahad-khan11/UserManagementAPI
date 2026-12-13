using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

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
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        context.Response.ContentType = "application/json";
        await context.Response.WriteAsJsonAsync(new { error = "An unexpected error occurred.", details = ex.Message });
    }
});

// 2. Authentication Middleware (checks X-Api-Key header)
const string ValidApiKey = "TechHiveSecretKey123";
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/swagger"))
    {
        await next();
        return;
    }

    if (!context.Request.Headers.TryGetValue("X-Api-Key", out var extractedKey) || extractedKey != ValidApiKey)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        await context.Response.WriteAsJsonAsync(new { error = "Unauthorized. Provide a valid X-Api-Key header." });
        return;
    }

    await next();
});

// 3. Request & Response Logging Middleware
app.Use(async (context, next) =>
{
    var logger = context.RequestServices.GetRequiredService<ILogger<Program>>();
    var startTime = DateTime.UtcNow;

    await next();

    var duration = DateTime.UtcNow - startTime;
    logger.LogInformation("HTTP {Method} {Path} responded {StatusCode} in {Duration}ms",
        context.Request.Method,
        context.Request.Path,
        context.Response.StatusCode,
        duration.TotalMilliseconds);
});

// Thread-safe user store
var users = new ConcurrentDictionary<int, User>();
users[1] = new User { Id = 1, Name = "Alice Johnson", Email = "alice@techhive.com", Department = "Engineering" };
users[2] = new User { Id = 2, Name = "Bob Smith", Email = "bob@techhive.com", Department = "HR" };
var nextId = 2;

static List<string> ValidateUser(UserDto dto)
{
    var results = new List<ValidationResult>();
    var context = new ValidationContext(dto);
    Validator.TryValidateObject(dto, context, results, validateAllProperties: true);
    return results.Select(r => r.ErrorMessage ?? "Validation error").ToList();
}

// CRUD Endpoints
app.MapGet("/users", () => Results.Ok(users.Values.OrderBy(u => u.Id)));

app.MapGet("/users/{id:int}", (int id) =>
    users.TryGetValue(id, out var user)
        ? Results.Ok(user)
        : Results.NotFound(new { error = $"User with ID {id} not found." }));

app.MapPost("/users", (UserDto dto) =>
{
    var errors = ValidateUser(dto);
    if (errors.Count > 0) return Results.BadRequest(new { errors });

    if (users.Values.Any(u => u.Email.Equals(dto.Email, StringComparison.OrdinalIgnoreCase)))
        return Results.Conflict(new { error = "A user with this email already exists." });

    var id = Interlocked.Increment(ref nextId);
    var user = new User { Id = id, Name = dto.Name.Trim(), Email = dto.Email.Trim(), Department = dto.Department.Trim() };
    users[id] = user;
    return Results.Created($"/users/{id}", user);
});

app.MapPut("/users/{id:int}", (int id, UserDto dto) =>
{
    if (!users.ContainsKey(id)) return Results.NotFound(new { error = $"User with ID {id} not found." });

    var errors = ValidateUser(dto);
    if (errors.Count > 0) return Results.BadRequest(new { errors });

    var updatedUser = new User { Id = id, Name = dto.Name.Trim(), Email = dto.Email.Trim(), Department = dto.Department.Trim() };
    users[id] = updatedUser;
    return Results.Ok(updatedUser);
});

app.MapDelete("/users/{id:int}", (int id) =>
    users.TryRemove(id, out _)
        ? Results.NoContent()
        : Results.NotFound(new { error = $"User with ID {id} not found." }));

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
