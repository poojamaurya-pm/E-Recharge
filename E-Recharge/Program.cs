using E_Recharge.Data;
using E_Recharge.Helpers;
using E_Recharge.Models.DTOs;
using E_Recharge.Repositories;
using E_Recharge.Repositories.IRepository;
using E_Recharge.Services;
using E_Recharge.Services.IService;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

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
builder.Services.AddSwaggerGen();

// Database configuration: SQL Server + EF Core DbContext.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Dependency injection: Controller -> Service -> Repository -> DbContext.
builder.Services.AddScoped<ICustomerRepository, CustomerRepository>();
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IUserService, UserService>();

var app = builder.Build();

// Global custom exception handling: converts exceptions into { message, error, code, data }.
app.UseCustomExceptionHandling();

// Framework-generated errors without a body (unknown route 404, wrong verb 405,
// unsupported Content-Type 415) also use the standard { message, error, code, data } envelope.
app.UseStatusCodePages(async statusCodeContext =>
{
    var response = statusCodeContext.HttpContext.Response;
    await response.WriteAsJsonAsync(ApiResponse.Fail(response.StatusCode));
});

// Create the database and tables on first run.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.EnsureCreated();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.MapControllers();

app.Run();
