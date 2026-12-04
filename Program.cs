
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using Serilog;
using Serilog.Context;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using FluentValidation;
using Token2Core.Middleware;
using Token2Core.Validators;
using WritePad.Data;
using WritePad.Services;
using Token2Core.Data;

// ===============================
// SERILOG CONFIGURATION
// ===============================
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .Enrich.FromLogContext()
    .WriteTo.Console(
        outputTemplate:
        "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}"
    )
    .WriteTo.File(
        "Logs/writepad-.log",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 30,
        outputTemplate:
        "[{Timestamp:yyyy-MM-dd HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}"
    )
    .CreateLogger();

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog();

// ===============================
// USER SECRETS DIAGNOSTICS
// ===============================
Console.WriteLine("================================");
Console.WriteLine($"Environment: {builder.Environment.EnvironmentName}");
Console.WriteLine($"JWT Key loaded: {!string.IsNullOrEmpty(builder.Configuration["Jwt:Key"])}");
Console.WriteLine($"Connection string loaded: {!string.IsNullOrEmpty(builder.Configuration.GetConnectionString("DefaultConnection"))}");
Console.WriteLine("================================");

// ===============================
// CONTROLLERS
// ===============================
builder.Services.AddControllers();

// ===============================
// RATE LIMITING
// ===============================
builder.Services.AddRateLimiter(options =>
{
    options.GlobalLimiter =
        PartitionedRateLimiter.Create<HttpContext, string>(
            httpContext =>
            {
                var ipAddress =
                    httpContext.Connection.RemoteIpAddress?.ToString()
                    ?? "unknown";

                return RateLimitPartition.GetFixedWindowLimiter(
                    ipAddress,
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 60,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    });
            });

    options.RejectionStatusCode =
        StatusCodes.Status429TooManyRequests;
});

// ===============================
// FLUENT VALIDATION
// ===============================
builder.Services.AddValidatorsFromAssemblyContaining<CreateNoteRequestValidator>();

// ===============================
// APPLICATION SERVICES
// ===============================
builder.Services.AddScoped<PasswordService>();

// ===============================
// REPOSITORY LAYER
// ===============================
builder.Services.AddScoped<INotesRepository, NotesRepository>();
builder.Services.AddScoped<IAttachmentRepository, AttachmentRepository>();
builder.Services.AddScoped<IAuditLogRepository, AuditLogRepository>();

// ===============================
// UNIT OF WORK
// ===============================
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

// ===============================
// NOTES SERVICE LAYER
// ===============================
builder.Services.AddScoped<INotesService, NotesService>();
builder.Services.AddScoped<IAttachmentService, AttachmentService>();

// ===============================
// CORS
// ===============================
builder.Services.AddCors(options =>
{
    options.AddPolicy("ReactPolicy", policy =>
    {
        policy
            .WithOrigins("http://localhost:5173")
            .AllowAnyHeader()
            .AllowAnyMethod()
            .WithExposedHeaders("X-Correlation-ID");
    });
});

// ===============================
// JWT AUTHENTICATION
// ===============================
var jwtKey = builder.Configuration["Jwt:Key"];
var jwtIssuer = builder.Configuration["Jwt:Issuer"];
var jwtAudience = builder.Configuration["Jwt:Audience"];

if (builder.Environment.IsEnvironment("Testing"))
{
    jwtKey ??= "WritePad_Test_Secret_Key_12345678901234567890";
    jwtIssuer ??= "WritePadTest";
    jwtAudience ??= "WritePadTestUsers";
}

if (string.IsNullOrWhiteSpace(jwtKey))
{
    throw new InvalidOperationException(
        "JWT Key is missing from configuration."
    );
}

if (string.IsNullOrWhiteSpace(jwtIssuer) ||
    string.IsNullOrWhiteSpace(jwtAudience))
{
    throw new InvalidOperationException(
        "JWT Issuer or Audience is missing from configuration."
    );
}

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,

                ValidIssuer = jwtIssuer,
                ValidAudience = jwtAudience,

                IssuerSigningKey = new SymmetricSecurityKey(
                    Encoding.UTF8.GetBytes(jwtKey)
                ),

                RoleClaimType = ClaimTypes.Role,
                NameClaimType = ClaimTypes.Name
            };

        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                Log.Warning(
                    context.Exception,
                    "JWT authentication failed"
                );

                return Task.CompletedTask;
            }
        };
    });

// ===============================
// DATABASE
// ===============================
var connectionString =
    builder.Configuration.GetConnectionString("DefaultConnection");

if (!builder.Environment.IsEnvironment("Testing"))
{
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException(
            "Database connection string is missing from configuration."
        );
    }

    builder.Services.AddDbContext<TokenDbContext>(options =>
    {
        options.UseSqlServer(
            connectionString,
            sqlOptions =>
            {
                sqlOptions.EnableRetryOnFailure(
                    maxRetryCount: 3,
                    maxRetryDelay: TimeSpan.FromSeconds(5),
                    errorNumbersToAdd: null
                );
            });
    });

    // ===============================
    // DATABASE HEALTH CHECK
    // ===============================
    builder.Services
        .AddHealthChecks()
        .AddDbContextCheck<TokenDbContext>(
            name: "database",
            failureStatus: HealthStatus.Unhealthy,
            tags: new[] { "ready" }
        );
}
else
{
    // Basic health registration for test environment
    builder.Services.AddHealthChecks();
}

// ===============================
// AUTHORIZATION
// ===============================
builder.Services.AddAuthorization();

// ===============================
// BUILD APPLICATION
// ===============================
var app = builder.Build();

Log.Information(
    "Current environment: {Environment}",
    app.Environment.EnvironmentName
);

// ===============================
// CORRELATION ID MIDDLEWARE
// ===============================
app.Use(async (context, next) =>
{
    var correlationId = Guid.NewGuid().ToString();

    context.TraceIdentifier = correlationId;

    using (LogContext.PushProperty("CorrelationId", correlationId))
    {
        Log.Information(
            "CORRELATION MIDDLEWARE EXECUTED: {CorrelationId}",
            correlationId
        );

        context.Response.OnStarting(() =>
        {
            context.Response.Headers["X-Correlation-ID"] =
                correlationId;

            return Task.CompletedTask;
        });

        await next();
    }
});

// ===============================
// SERILOG REQUEST LOGGING
// ===============================
app.UseSerilogRequestLogging();

// ===============================
// GLOBAL EXCEPTION HANDLING
// ===============================
app.UseMiddleware<GlobalExceptionMiddleware>();

// ===============================
// HTTPS REDIRECTION
// ===============================
app.UseHttpsRedirection();

// ===============================
// CORS
// ===============================
app.UseCors("ReactPolicy");

// ===============================
// RATE LIMITING
// ===============================
app.UseRateLimiter();

// ===============================
// JWT AUTHENTICATION
// ===============================
app.UseAuthentication();

// ===============================
// USER ID MIDDLEWARE
// ===============================
app.UseMiddleware<UserIdMiddleware>();

// ===============================
// AUTHORIZATION
// ===============================
app.UseAuthorization();

// ===============================
// MAP CONTROLLERS
// ===============================
app.MapControllers();

// ===============================
// LIVENESS CHECK
// Checks whether API process is running
// ===============================
app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false
});

// ===============================
// READINESS CHECK
// Checks whether database is reachable
// ===============================
app.MapHealthChecks("/health/ready", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

// Keep existing /health endpoint
app.MapHealthChecks("/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = check => check.Tags.Contains("ready")
});

// ===============================
// CREATE ADMIN ACCOUNT
// ===============================
if (!app.Environment.IsEnvironment("Testing"))
{
    try
    {
        await AdminSeeder.SeedAdminAsync(app.Services);
    }
    catch (Exception ex)
    {
        Log.Error(ex,
            "Admin seeding failed during startup. Application will continue.");
    }
}
// ===============================
// RUN APPLICATION
// ===============================
Log.Information("WritePad API is starting");

try
{
    app.Run();
}
finally
{
    Log.CloseAndFlush();
}

// ===============================
// MAKE PROGRAM ACCESSIBLE TO TEST PROJECT
// ===============================
public partial class Program
{
}
