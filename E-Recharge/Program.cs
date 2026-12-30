using System.Data;
using System.Text;
using E_Recharge.Data;
using E_Recharge.Helpers;
using E_Recharge.Models.DTOs;
using E_Recharge.Repositories;
using E_Recharge.Repositories.IRepository;
using E_Recharge.Services;
using E_Recharge.Services.IService;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// Automatic model validation errors also use the standard ApiResponse format.
builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        // Do not let MVC wrap client errors (404, 405, 415, ...) in ProblemDetails;
        // UseStatusCodePages below writes them as ApiResponse instead.
        options.SuppressMapClientErrors = true;

        options.InvalidModelStateResponseFactory = context =>
        {
            var errors = context.ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .Where(m => !string.IsNullOrWhiteSpace(m))
                .Distinct()
                .ToList();

            var response = ApiResponse.Fail(
                StatusCodes.Status400BadRequest,
                "Validation failed.",
                errors.Count > 0 ? string.Join(" ", errors) : "Invalid request data.");

            return new BadRequestObjectResult(response);
        };
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    // Adds the Swagger "Authorize" button so a token from /api/User/Login can be tested.
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste the accessToken returned by POST api/User/Login (without the word Bearer)."
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

// Database configuration: repositories use Dapper with SQL Server (Microsoft.Data.SqlClient).
string connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing.");
builder.Services.AddScoped<IDbConnection>(_ => new SqlConnection(connectionString));

// AppDbContext is kept only for EF Core migrations (dotnet ef database update);
// repositories do not use it for database operations.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(connectionString));

// Dependency injection: Controller -> Service -> Repository (Dapper) -> SQL Server.
builder.Services.AddHttpContextAccessor();          // lets CurrentUserHelper read the JWT user in services
builder.Services.AddScoped<CurrentUserHelper>();
builder.Services.AddScoped<ICustomerRepository, CustomerRepository>();
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IRechargeRepository, RechargeRepository>();
builder.Services.AddScoped<IRechargeService, RechargeService>();

// JWT settings from the "Jwt" section of appsettings.json.
var jwtSettings = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
    ?? throw new InvalidOperationException("JWT settings are missing from appsettings.json.");

if (string.IsNullOrWhiteSpace(jwtSettings.Key) || Encoding.UTF8.GetByteCount(jwtSettings.Key) < 32)
    throw new InvalidOperationException("Jwt:Key must be at least 32 characters long.");
if (string.IsNullOrWhiteSpace(jwtSettings.Issuer) || string.IsNullOrWhiteSpace(jwtSettings.Audience))
    throw new InvalidOperationException("Jwt:Issuer and Jwt:Audience are required.");
if (jwtSettings.ExpiryMinutes <= 0)
    throw new InvalidOperationException("Jwt:ExpiryMinutes must be greater than zero.");

builder.Services.AddSingleton(jwtSettings);

// Token validation: every protected request with "Authorization: Bearer <token>" is checked here.
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtSettings.Issuer,
            ValidAudience = jwtSettings.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Key)),
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();

// Global custom exception handling: converts exceptions into { message, error, code, data }.
app.UseCustomExceptionHandling();

// Framework-generated errors without a body (unknown route 404, wrong verb 405,
// unsupported Content-Type 415, missing/invalid token 401, forbidden role 403)
// also use the standard { message, error, code, data } envelope.
app.UseStatusCodePages(async statusCodeContext =>
{
    var response = statusCodeContext.HttpContext.Response;
    await response.WriteAsJsonAsync(ApiResponse.Fail(response.StatusCode));
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Authentication reads/validates the JWT; Authorization enforces [Authorize] / [Authorize(Roles = ...)].
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
