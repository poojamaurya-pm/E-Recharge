# E-Recharge API — Customer & User Modules (Step-by-Step Practical Guide)

This project is a small, focused ASP.NET Core Web API with **two modules**:

| Module | Operation | HTTP Method | Route |
|---|---|---|---|
| Customer | Add Customer | `POST` | `/api/Customer/RegisterCustomer` |
| Customer | Update Customer | `PUT` | `/api/Customer/UpdateCustomer/{id}` |
| Customer | Get All Customers | `GET` | `/api/Customer/GetAllCustomer` |
| Customer | Get Customer By Id | `GET` | `/api/Customer/GetCustomerById/{id}` |
| Customer | Get My Customers (agent id from token) | `GET` | `/api/Customer/GetCustomerAgentBy` |
| User | Add User (Admin / Agent) | `POST` | `/api/User/AddUser` |
| User | Login (generate JWT access token) | `POST` | `/api/User/Login` |

All endpoints use the same simple flow required for this project:

```
Route → [JWT auth / role check] → Controller → Service (via IService) → Repository (via IRepository) → AppDbContext → SQL Server
```

**Authentication in one line:** `POST /api/User/Login` returns a JWT `accessToken`; protected
requests send `Authorization: Bearer <accessToken>`. `CustomerController` has
`[Authorize(Roles = "agent")]` (Admin token gets `403`), `UserController` has `[AllowAnonymous]`.
`GetCustomerAgentBy` takes **no agentId in the URL** — it reads the logged-in agent's `Users.Id`
from the token (`sub` claim) and returns only that agent's customers.

**Every API response — success or error — uses one standard JSON envelope:**

```json
{
  "message": "Human-readable result summary",
  "error": null,
  "code": 200,
  "data": { }
}
```

- `message` — short description of what happened (e.g. `"Customer registered successfully."`).
- `error` — `null` on success; the error reason on failure.
- `code` — the HTTP status code (also sent as the HTTP response status).
- `data` — the payload on success; `null` on failure.

---

## 1. Architecture (what happens on a request)

```
HTTP Request + JSON body (request DTO)
   │
   ▼
API Route  (e.g. POST /api/Customer/RegisterCustomer)     attribute on CustomerController
   │
   ▼
CustomerController / UserController                        receives DTO, calls service, wraps reply
   │
   ▼
IService  →  CustomerService / UserService                 business rules, validation, mapping
   │                                                         throws custom AppException subclasses
   ▼
IRepository  →  CustomerRepository / UserRepository        only database operations (entities)
   │
   ▼
AppDbContext (EF Core)                                     generates parameterised SQL
   │
   ▼
SQL Server  (ERechargeCustomerDb → dbo.Customers / Users / Roles)
   │
   ▼
Response DTO (CustomerResponse / UserResponse)             placed inside ApiResponse.Data (201 / 200)
   │
   ▼
ApiResponse { message, error, code, data }                  sent as JSON by the controller
```

If anything fails, the **global `ExceptionHandlingMiddleware`** converts the exception into
`ApiResponse.Fail(...)` with the matching HTTP status code:

| Exception thrown | HTTP status | Envelope `message` | Example `error` |
|---|---|---|---|
| `BadRequestException` | `400 Bad Request` | `"Bad request."` | User is not an Agent; mobile number invalid |
| `UnauthorizedException` | `401 Unauthorized` | `"Unauthorized."` | Invalid email or password; inactive account; missing user id in token |
| `NotFoundException` | `404 Not Found` | `"Resource not found."` | Customer 99 not found. |
| `ConflictException` | `409 Conflict` | `"Conflict."` | Duplicate email or meter number |
| `DbUpdateException` | `409 Conflict` | `"Conflict."` | Safety net for unique/FK database constraints |
| Any other `Exception` | `500 Internal Server Error` | `"Server error."` | `"An unexpected error occurred."` (details logged) |

Model validation errors from DataAnnotations (`[Required]`, `[EmailAddress]`, `[Range]`, ...) on
the DTOs — and malformed/missing JSON bodies — are caught by `[ApiController]` and returned as
`400 Bad Request` in the same envelope (`message: "Validation failed."`, joined field errors in `error`).

Framework-level errors that never reach a controller also use the same envelope through
`UseStatusCodePages`: missing/invalid/expired token (`401`), wrong role (`403`), unknown route /
non-numeric id (`404`), wrong HTTP verb (`405`), unsupported `Content-Type` (`415`).

**Rule of thumb for the viva**

| Layer | Responsibility | Should NOT contain |
|---|---|---|
| Controller | Receive HTTP request, read claims (`User.FindFirstValue(ClaimTypes.NameIdentifier)`), call service, wrap result in `ApiResponse` | Business rules, SQL, try/catch blocks |
| Service | Business rules / validation / normalisation / entity ↔ DTO mapping; password check + token call; throw custom exceptions | SQL, HTTP types, `ApiResponse` |
| Repository | Database operations only (CRUD + queries on entities) | Business rules |
| Entity model | Data shape of a database table (POCO) | API-only concerns |
| DTO | Data shape of an HTTP request or response (`ApiResponse`, `*Request`, `*Response`) | Database mapping |
| Helpers | Reusable logic (hashing, cleaning, JWT creation, constants) + exception middleware | Database access |
| Exceptions | Custom exception classes carrying an HTTP status code | Database access, response formatting |
| DbContext | Map entities ↔ database tables, unique indexes, FKs | Business rules |

---

## 2. Folder Structure

```
E-Recharge/
├── Controllers/
│   ├── CustomerController.cs             # Customer endpoints, [Authorize(Roles = "agent")]
│   └── UserController.cs                 # AddUser + Login endpoints, [AllowAnonymous]
├── Services/
│   ├── IService/
│   │   ├── ICustomerService.cs           # service interface (DTO in, DTO out)
│   │   └── IUserService.cs               # AddUserAsync, LoginAsync
│   ├── CustomerService.cs                # customer business rules + mapping
│   └── UserService.cs                    # add user, login, token generation
├── Repositories/
│   ├── IRepository/
│   │   ├── ICustomerRepository.cs        # repository interface (entities)
│   │   └── IUserRepository.cs
│   ├── CustomerRepository.cs             # Customer SQL via AppDbContext
│   └── UserRepository.cs                 # User SQL via AppDbContext
├── Models/                               # ONLY database entities
│   ├── Customer.cs                       # Customer table model (includes AgentId)
│   ├── User.cs                           # Users table model (Admin / Agent)
│   ├── Role.cs                           # Roles lookup table model
│   └── DTOs/                             # API request/response models (NOT tables)
│       ├── AddUserRequest.cs             # POST AddUser body (plain password)
│       ├── UserResponse.cs               # user data returned (no PasswordHash)
│       ├── LoginRequest.cs               # POST Login body (email + password)
│       ├── LoginResponse.cs              # accessToken, tokenType, expiresAt, role, user
│       ├── CustomerRequest.cs            # POST Register / PUT Update body
│       ├── CustomerResponse.cs           # customer data returned
│       └── ApiResponse.cs                # standard { message, error, code, data } envelope
├── Exceptions/                           # custom business exceptions
│   ├── AppException.cs                   # base exception with StatusCode
│   ├── BadRequestException.cs            # 400
│   ├── UnauthorizedException.cs          # 401 (bad login credentials / inactive account)
│   ├── NotFoundException.cs              # 404
│   └── ConflictException.cs              # 409
├── Helpers/                              # reusable helpers + global error middleware
│   ├── AppConstants.cs                   # AdminRoleId = 1, AgentRoleId = 2
│   ├── PasswordHasher.cs                 # PBKDF2 Hash + Verify (used by AddUser and Login)
│   ├── JwtSettings.cs                    # Jwt:Key, Issuer, Audience, ExpiryMinutes
│   ├── JwtTokenHelper.cs                 # GenerateAccessToken -> signed JWT (HS256)
│   ├── ValidationHelper.cs               # CleanText, CleanUpper, CleanEmail, mobile/password checks
│   └── ExceptionHandlingMiddleware.cs    # converts exceptions to ApiResponse.Fail(...)
├── Data/
│   └── AppDbContext.cs                   # DbSets + OnModelCreating (tables only)
├── Migrations/
│   ├── 20261229151203_AddUserCustomerAndRoleTables.cs
│   ├── 20261229151203_AddUserCustomerAndRoleTables.Designer.cs
│   └── AppDbContextModelSnapshot.cs
├── Properties/launchSettings.json        # http://localhost:5137
├── appsettings.json                      # SQL Server connection string + Jwt section
├── E-Recharge.http                       # sample requests in order (includes Login + Bearer token)
├── Program.cs                            # DI, JWT auth, exception middleware, status code pages, Swagger, EnsureCreated
└── E-Recharge.csproj                     # EF Core SqlServer, JwtBearer, EF Tools, Swashbuckle
```

**Folder rules**

- Every service interface lives in `Services/IService/`; implementations stay one level up.
- Every repository interface lives in `Repositories/IRepository/`; implementations stay one level up.
- Entities live in `Models/`; DTOs (including `ApiResponse`) live in `Models/DTOs/`.
- Reusable static helpers and the exception middleware live in `Helpers/`.
- Custom exception classes live in `Exceptions/`.

Namespaces follow the folders:

| Folder | Namespace |
|---|---|
| `Services/IService` | `E_Recharge.Services.IService` |
| `Services` | `E_Recharge.Services` |
| `Repositories/IRepository` | `E_Recharge.Repositories.IRepository` |
| `Repositories` | `E_Recharge.Repositories` |
| `Models` | `E_Recharge.Models` |
| `Models/DTOs` | `E_Recharge.Models.DTOs` |
| `Exceptions` | `E_Recharge.Exceptions` |
| `Helpers` | `E_Recharge.Helpers` |

---

## 3. DTOs vs Entities (what becomes a table?)

| Class | Folder | Purpose | Database table? |
|---|---|---|---|
| `Customer` | `Models/` | Customer row | Yes → `Customers` |
| `User` | `Models/` | Admin / Agent login row | Yes → `Users` |
| `Role` | `Models/` | Admin / Agent lookup row | Yes → `Roles` |
| `AddUserRequest` | `Models/DTOs/` | Request body for `AddUser` | **No** |
| `UserResponse` | `Models/DTOs/` | User data returned by AddUser / inside LoginResponse | **No** |
| `LoginRequest` | `Models/DTOs/` | Request body for `Login` (email + password) | **No** |
| `LoginResponse` | `Models/DTOs/` | JWT `accessToken`, `tokenType`, `expiresAt`, `role`, `user` | **No** |
| `CustomerRequest` | `Models/DTOs/` | Request body for Register / Update | **No** |
| `CustomerResponse` | `Models/DTOs/` | Response data for customer endpoints | **No** |
| `ApiResponse` | `Models/DTOs/` | Standard envelope wrapping every response (`message`, `error`, `code`, `data`) | **No** |

**Only the three entity models are mapped in `AppDbContext`:**

```csharp
public DbSet<Customer> Customers => Set<Customer>();
public DbSet<User> Users => Set<User>();
public DbSet<Role> Roles => Set<Role>();

protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    // Only real database entities (Customers, Roles, Users) are configured as tables here.
    // DTOs in Models/DTOs are not entities and are never part of the EF model.
    modelBuilder.Entity<Customer>(...);
    modelBuilder.Entity<Role>(...);
    modelBuilder.Entity<User>(...);
}
```

DTOs are never added as `DbSet` and never configured in `OnModelCreating`, so EF Core never
creates tables for them. Repositories work only with entities; controllers and services exchange
DTOs. Mapping is done with static `From(...)` methods:

```csharp
// Models/DTOs/CustomerResponse.cs
public static CustomerResponse From(Customer customer) => new()
{
    Id = customer.Id,
    Name = customer.Name,
    MobileNumber = customer.MobileNumber,
    Address = customer.Address,
    MeterNumber = customer.MeterNumber,
    AgentId = customer.AgentId,
    IsActive = customer.IsActive,
    CreatedAt = customer.CreatedAt
};
```

```csharp
// Models/DTOs/UserResponse.cs  (never includes PasswordHash)
public static UserResponse From(User user) => new()
{
    Id = user.Id,
    Name = user.Name,
    Email = user.Email,
    RoleId = user.RoleId,
    IsActive = user.IsActive,
    CreatedAt = user.CreatedAt
};
```

**Why DTOs are useful**

- `CustomerRequest` contains only editable fields (`Name`, `MobileNumber`, `Address`, `MeterNumber`,
  `AgentId`). A client cannot inject `Id`, `CreatedAt` or `IsActive` while registering/updating.
- `AddUserRequest` and `LoginRequest` accept a plain `Password`; the entity `User` stores only `PasswordHash`.
- `UserResponse` (and `LoginResponse.User`) hides `PasswordHash` explicitly.
- `LoginResponse` is the only place the generated JWT `accessToken` is returned.
- `ApiResponse` gives clients one predictable JSON shape for both success and failure.
- The API JSON contract can change independently of the database schema.

---

## 4. Helpers, Exceptions & Response Envelope

Reusable logic lives in `Helpers/`, custom business errors in `Exceptions/`, and the response
wrapper in `Models/DTOs/ApiResponse.cs`, so each service reads like a list of business steps.

### `Helpers/AppConstants.cs`

```csharp
public static class AppConstants
{
    // Roles.Id values seeded in AppDbContext.
    public const int AdminRoleId = 1;
    public const int AgentRoleId = 2;
}
```

Used by `AddUserRequest` (`[Range(AppConstants.AdminRoleId, AppConstants.AgentRoleId)]`),
`CustomerService` (agent role check) and `UserService` (error message).

### `Helpers/PasswordHasher.cs`

```csharp
public static class PasswordHasher
{
    public static string Hash(string password) { /* PBKDF2-SHA256, 100k iterations, random 16-byte salt */ }
    public static bool Verify(string password, string storedHash) { /* FixedTimeEquals check, used by Login */ }
}
```

Stored format: `pbkdf2$100000$<base64 salt>$<base64 hash>`. Plain passwords are never stored.
`AddUserAsync` uses `Hash`; `LoginAsync` uses `Verify` against the stored hash.

### `Helpers/ValidationHelper.cs`

```csharp
public static class ValidationHelper
{
    public static string CleanText(string? value)  => value?.Trim() ?? string.Empty;
    public static string CleanUpper(string? value) => value?.Trim().ToUpperInvariant() ?? string.Empty;
    public static string CleanEmail(string? value) => value?.Trim().ToLowerInvariant() ?? string.Empty;

    public static void ValidateMobileNumber(string mobileNumber) { /* >= 10 digits, digits only */ }
    public static void ValidatePassword(string? password)       { /* at least 6 characters */ }
}
```

Invalid values throw `BadRequestException`, so the global middleware turns them into `400` responses.
Used by `CustomerService` (trim fields, upper-case meter number, mobile check) and `UserService`
(trim name, lower-case email, password check).

### `Helpers/JwtSettings.cs`

```csharp
public class JwtSettings
{
    public const string SectionName = "Jwt";
    public string Key { get; set; } = string.Empty;        // secret signing key (>= 32 chars)
    public string Issuer { get; set; } = string.Empty;     // "ERechargeAPI"
    public string Audience { get; set; } = string.Empty;   // "ERechargeClients"
    public int ExpiryMinutes { get; set; } = 60;           // token lifetime
}
```

Bound from `appsettings.json` and registered as a singleton in `Program.cs`; injected into `UserService`.

```json
"Jwt": {
  "Key": "ERecharge-Super-Secret-JWT-Signing-Key-Change-This-In-Production-2026!",
  "Issuer": "ERechargeAPI",
  "Audience": "ERechargeClients",
  "ExpiryMinutes": 60
}
```

### `Helpers/JwtTokenHelper.cs`

```csharp
public static (string Token, DateTime ExpiresAt) GenerateAccessToken(
    User user, string role, JwtSettings settings)
{
    var claims = new List<Claim>
    {
        new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),          // "sub" = Users.Id
        new(JwtRegisteredClaimNames.Email, user.Email),                // "email"
        new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),   // unique token id
        new(JwtRegisteredClaimNames.UniqueName, user.Name),            // "unique_name"
        new("role", role)                                              // "role" = "agent" / "admin"
    };

    var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.Key));
    var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);
    DateTime expiresAt = DateTime.UtcNow.AddMinutes(settings.ExpiryMinutes);

    var token = new JwtSecurityToken(
        issuer: settings.Issuer,
        audience: settings.Audience,
        claims: claims,
        notBefore: DateTime.UtcNow,
        expires: expiresAt,
        signingCredentials: credentials);

    return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
}
```

A generated Agent token decodes to:

```json
// header
{ "alg": "HS256", "typ": "JWT" }
// payload
{
  "sub": "2",
  "email": "agent1@erecharge.in",
  "jti": "6707f8eb-3576-4d9d-9839-08c200309d37",
  "unique_name": "Ravi Kumar",
  "role": "agent",
  "nbf": 1798557981,
  "exp": 1798561581,
  "iss": "ERechargeAPI",
  "aud": "ERechargeClients"
}
```

`role` is lower-cased (`"agent"` / `"admin"`) because `[Authorize(Roles = "agent")]` role matching
is case-sensitive. `sub` is the `Users.Id`; after validation it is available as
`ClaimTypes.NameIdentifier`, which `CustomerController.GetCustomerAgentBy` reads directly:

```csharp
[HttpGet("GetCustomerAgentBy")]
public async Task<ActionResult<ApiResponse>> GetCustomerAgentBy()
{
    // Agent id comes from the "sub" claim of the JWT, not from the URL/body,
    // so an agent can only fetch their own customers.
    string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
    if (!int.TryParse(userId, out int agentId))
        throw new UnauthorizedException("User id is missing from the access token.");

    var list = await _customerService.GetCustomerAgentByAsync(agentId);
    return Ok(ApiResponse.Success(list, "Agent customers fetched successfully."));
}
```

Because the agent id comes from the signed token, an agent cannot ask for another agent's
customers by changing a URL value; there is no `agentId` parameter anymore.

### Custom Exceptions (`Exceptions/`)

All business exceptions derive from `AppException`, which simply carries an HTTP status code:

```csharp
public class AppException : Exception
{
    public int StatusCode { get; }
    public AppException(string message, int statusCode) : base(message) => StatusCode = statusCode;
}

public class BadRequestException : AppException   // 400 - invalid input / business rule
{ public BadRequestException(string message) : base(message, 400) { } }

public class UnauthorizedException : AppException // 401 - bad login credentials / inactive account
{ public UnauthorizedException(string message) : base(message, 401) { } }

public class NotFoundException : AppException     // 404 - record does not exist
{ public NotFoundException(string message) : base(message, 404) { } }

public class ConflictException : AppException     // 409 - duplicate unique value
{ public ConflictException(string message) : base(message, 409) { } }
```

Why custom exceptions instead of `KeyNotFoundException` / `ArgumentException` / `InvalidOperationException`?
The exception name states the HTTP meaning (`NotFound`, `BadRequest`, `Unauthorized`, `Conflict`),
the status code lives in one place, and the service layer never needs to know about `HttpContext` or `ApiResponse`.
For the viva: this is a simple application of the **exception hierarchy** concept; every subclass is
caught by the single `catch (AppException ex)` block.

### Standard Response Envelope (`Models/DTOs/ApiResponse.cs`)

```csharp
public class ApiResponse
{
    public string Message { get; set; } = string.Empty;
    public string? Error { get; set; }
    public int Code { get; set; }
    public object? Data { get; set; }

    public static ApiResponse Success(object? data, string message, int code = 200) => new()
    {
        Message = message, Error = null, Code = code, Data = data
    };

    public static ApiResponse Fail(int code, string? message = null, string? error = null)
    {
        string defaultMessage = DefaultMessageFor(code);   // 400/401/403/404/405/409/415/5xx text
        string resolvedMessage = message ?? defaultMessage;
        return new ApiResponse
        {
            Message = resolvedMessage,
            Error = error ?? resolvedMessage,
            Code = code,
            Data = null
        };
    }
}
```

Examples of the three shapes a client can receive:

```json
// Success (200 / 201)
{ "message": "Customer fetched successfully.", "error": null, "code": 200, "data": { "id": 1, "name": "Asha Sharma" } }

// Business error (404)
{ "message": "Resource not found.", "error": "Customer 999 not found.", "code": 404, "data": null }

// Validation / framework error (400 / 405 / 415 ...)
{ "message": "Validation failed.", "error": "Name is required. Enter a valid email address.", "code": 400, "data": null }
```

`data` is typed `object?` so one envelope class can carry a single customer, a user, or a list
without a generic class at every call site — simple and enough for this project.

### Global Exception Middleware (`Helpers/ExceptionHandlingMiddleware.cs`)

Registered first in `Program.cs` with `app.UseCustomExceptionHandling();` (an extension method
wrapping `app.UseMiddleware<ExceptionHandlingMiddleware>()`):

```csharp
public async Task InvokeAsync(HttpContext context)
{
    try
    {
        await next(context);
    }
    catch (AppException ex)           // BadRequest(400), Unauthorized(401), NotFound(404), Conflict(409)
    {
        await WriteErrorAsync(context, ApiResponse.Fail(ex.StatusCode, error: ex.Message));
    }
    catch (DbUpdateException ex)      // safety net for unique/FK constraint violations -> 409
    {
        logger.LogError(ex, "Database update conflict");
        await WriteErrorAsync(context, ApiResponse.Fail(409, "Conflict.",
            "The request conflicts with an existing record."));
    }
    catch (Exception ex)              // anything unexpected -> 500 (details logged, not exposed)
    {
        logger.LogError(ex, "Unhandled exception");
        await WriteErrorAsync(context, ApiResponse.Fail(500, "Server error.",
            "An unexpected error occurred."));
    }
}

private static async Task WriteErrorAsync(HttpContext context, ApiResponse response)
{
    if (context.Response.HasStarted) return;
    context.Response.Clear();
    context.Response.StatusCode = response.Code;
    context.Response.ContentType = "application/json";
    await context.Response.WriteAsJsonAsync(response);
}
```

**How every kind of response gets the envelope**

| Situation | Who produces the envelope |
|---|---|
| Endpoint succeeds (`200` / `201`) | Controller returns `ApiResponse.Success(data, message, code)` |
| Service throws `BadRequestException` / `UnauthorizedException` / `NotFoundException` / `ConflictException` | `ExceptionHandlingMiddleware` (`catch (AppException)`) |
| Database unique/FK constraint violation | `ExceptionHandlingMiddleware` (`catch (DbUpdateException)`) -> `409` |
| Unexpected exception | `ExceptionHandlingMiddleware` (`catch (Exception)`) -> `500` |
| DataAnnotations / JSON body / model binding errors | `InvalidModelStateResponseFactory` in `Program.cs` -> `ApiResponse.Fail(400, "Validation failed.", joinedErrors)` |
| Missing/invalid/expired token (`401`), wrong role (`403`) | JWT authentication/authorization leaves an empty 401/403 -> `app.UseStatusCodePages(...)` -> `ApiResponse.Fail(response.StatusCode)` |
| Unknown route or `{id:int}` mismatch (`404`), wrong verb (`405`), wrong `Content-Type` (`415`) | `app.UseStatusCodePages(...)` -> `ApiResponse.Fail(response.StatusCode)` |

Why `UseStatusCodePages` is needed: those framework errors normally produce an **empty body**.
`options.SuppressMapClientErrors = true` stops MVC from writing default `ProblemDetails` JSON for
client errors, and then `UseStatusCodePages` writes our uniform `ApiResponse` instead:

```csharp
builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.SuppressMapClientErrors = true;
        options.InvalidModelStateResponseFactory = context => { /* ApiResponse.Fail(400, ...) */ };
    });

var app = builder.Build();

app.UseCustomExceptionHandling();                      // 1. exceptions -> ApiResponse
app.UseStatusCodePages(async statusCodeContext =>      // 2. empty 401/403/404/405/415 -> ApiResponse
{
    var response = statusCodeContext.HttpContext.Response;
    await response.WriteAsJsonAsync(ApiResponse.Fail(response.StatusCode));
});
// ... Swagger, UseAuthentication(), UseAuthorization(), MapControllers() ...
```

Middleware order matters: `UseCustomExceptionHandling()` is registered **before** the status-code
pages, authentication/authorization, Swagger and `MapControllers()`, so it wraps the whole pipeline.
In the `try/catch` chain, `AppException` is caught before the general `Exception`, and specific first
(`AppException` -> `DbUpdateException` -> `Exception`).

---

## 5. Database Tables (entities in `AppDbContext.OnModelCreating`)

### Table 1: `Roles` — lookup for `RoleId`

| Column | SQL Type | Notes |
|---|---|---|
| `Id` | `int` | `1 = Admin`, `2 = Agent` (seeded) |
| `Name` | `nvarchar(20)` | Required, unique |

```csharp
entity.HasData(
    new Role { Id = 1, Name = "Admin" },
    new Role { Id = 2, Name = "Agent" });
```

### Table 2: `Users` — login information for Admin and Agents

| Column | SQL Type | Notes |
|---|---|---|
| `Id` | `int` (identity) | Primary key |
| `Name` | `nvarchar(100)` | Required |
| `Email` | `nvarchar(200)` | Required, **unique index** |
| `PasswordHash` | `nvarchar(400)` | Required — PBKDF2 hash, never plain password |
| `RoleId` | `int` | Foreign key → `Roles.Id` (`1 = Admin`, `2 = Agent`) |
| `IsActive` | `bit` | Default `true` |
| `CreatedAt` | `datetime2` | Default `SYSDATETIME()` |

### Table 3: `Customers`

| Column | SQL Type | Notes |
|---|---|---|
| `Id` | `int` (identity) | Primary key |
| `Name` | `nvarchar(100)` | Required |
| `MobileNumber` | `nvarchar(15)` | Required |
| `Address` | `nvarchar(300)` | Required |
| `MeterNumber` | `nvarchar(50)` | Required, **unique index** |
| `AgentId` | `int` | Foreign key → `Users.Id` (must be a user with `RoleId = 2`) |
| `IsActive` | `bit` | Default `true` |
| `CreatedAt` | `datetime2` | Default `SYSDATETIME()` |

### Relationships

```
Roles (1) ──────< (many) Users
  Id                    RoleId        FK_Users_Roles_RoleId

Users (1) ──────< (many) Customers
  Id                    AgentId       FK_Customers_Users_AgentId
```

`AgentId` is kept as a plain integer FK (with `DeleteBehavior.Restrict`) so the JSON response
stays flat and there are no circular references:

```csharp
entity.HasOne<User>()
      .WithMany()
      .HasForeignKey(c => c.AgentId)
      .OnDelete(DeleteBehavior.Restrict);
```

### Migration and database creation

- An EF Core migration matching the current model exists in `Migrations/`
  (`AddUserCustomerAndRoleTables`): creates `Roles`, `Users`, `Customers`, the two FKs, unique
  indexes on `Users.Email`, `Roles.Name`, `Customers.MeterNumber`, and seeds `Admin` / `Agent`.
- `Program.cs` currently uses `db.Database.EnsureCreated()` so the database and tables are created
  automatically on first run.
- If you prefer migrations instead, drop the EnsureCreated database first and switch the startup
  line to `db.Database.Migrate()` (do not mix EnsureCreated and Migrate on the same database).

---

## 6. Endpoint Flows — Step by Step

> **Authorization:** `UserController` is `[AllowAnonymous]` (AddUser and Login need no token).
> `CustomerController` is `[Authorize(Roles = "agent")]`, so every customer request must send
> `Authorization: Bearer <accessToken>` from an Agent login. No/invalid token → `401`; Admin token → `403`.

### 6.1 Add User (`POST /api/User/AddUser`)

```
AddUserRequest → UserController.AddUser → IUserService → UserService.AddUserAsync
              → IUserRepository → UserRepository.AddAsync → AppDbContext.SaveChangesAsync → Users
              → UserResponse (mapped from saved User)
```

**Request**

```json
{
  "name": "Ravi Kumar",
  "email": "agent1@erecharge.in",
  "password": "Agent@123",
  "roleId": 2
}
```

**DTO `Models/DTOs/AddUserRequest.cs`** — only accepts a plain `Password`; `RoleId` limited to 1–2:

```csharp
public class AddUserRequest
{
    [Required, StringLength(100)] public string Name { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(200)] public string Email { get; set; } = string.Empty;

    [Required, StringLength(100, MinimumLength = 6)] public string Password { get; set; } = string.Empty;

    [Range(AppConstants.AdminRoleId, AppConstants.AgentRoleId)] public int RoleId { get; set; }
}
```

**`Services/UserService.cs`** — business rules using helpers:

```csharp
string name = ValidationHelper.CleanText(request.Name);
string email = ValidationHelper.CleanEmail(request.Email);

if (name.Length == 0) throw new BadRequestException("Name is required.");
if (email.Length == 0) throw new BadRequestException("Email is required.");
ValidationHelper.ValidatePassword(request.Password);

if (!await users.RoleExistsAsync(request.RoleId))
    throw new BadRequestException($"Role {request.RoleId} does not exist. ...");
if (await users.EmailExistsAsync(email))
    throw new ConflictException($"A user with email '{email}' already exists.");

var user = new User
{
    Name = name,
    Email = email,
    PasswordHash = PasswordHasher.Hash(request.Password),
    RoleId = request.RoleId,
    IsActive = true,
    CreatedAt = DateTime.Now
};

User created = await users.AddAsync(user);
return UserResponse.From(created);
```

**`Repositories/UserRepository.cs`** — only DB operations:

```csharp
public async Task<User> AddAsync(User user)
{
    db.Users.Add(user);
    await db.SaveChangesAsync();     // INSERT INTO Users ...
    return user;                     // Id filled by SQL Server IDENTITY
}

public Task<bool> EmailExistsAsync(string email) => db.Users.AnyAsync(u => u.Email == email);
public Task<bool> RoleExistsAsync(int roleId) => db.Roles.AnyAsync(r => r.Id == roleId);
public Task<User?> GetByIdAsync(int id) => db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
```

**Response (`201 Created`)** — controller wraps the saved `UserResponse` in the standard envelope:

```json
{
  "message": "User added successfully.",
  "error": null,
  "code": 201,
  "data": {
    "id": 2,
    "name": "Ravi Kumar",
    "email": "agent1@erecharge.in",
    "roleId": 2,
    "isActive": true,
    "createdAt": "2026-12-29T20:46:28.4386704+05:30"
  }
}
```

Duplicate email response (`409 Conflict`):

```json
{
  "message": "Conflict.",
  "error": "A user with email 'agent1@erecharge.in' already exists.",
  "code": 409,
  "data": null
}
```

---

### 6.2 Add Customer (`POST /api/Customer/RegisterCustomer`)

```
CustomerRequest → CustomerController.Register → ICustomerService → CustomerService.RegisterAsync
               → ICustomerRepository → CustomerRepository.AddAsync → SaveChangesAsync → Customers
               → CustomerResponse
```

**Request** (`agentId` = Users.Id of an Agent, e.g. 2)

```json
{
  "name": "Asha Sharma",
  "mobileNumber": "9876543210",
  "address": "12 MG Road, Pune",
  "meterNumber": "MTR-1001",
  "agentId": 2
}
```

**`Models/DTOs/CustomerRequest.cs`** — only editable fields:

```csharp
[Required, StringLength(100)] public string Name { get; set; } = string.Empty;
[Required, StringLength(15)]  public string MobileNumber { get; set; } = string.Empty;
[Required, StringLength(300)] public string Address { get; set; } = string.Empty;
[Required, StringLength(50)]  public string MeterNumber { get; set; } = string.Empty;
[Range(1, int.MaxValue)]      public int AgentId { get; set; }
```

**`Services/CustomerService.cs`** — business rules for register:

1. Normalise via helpers: trim text, upper-case meter number (`mtr-1001` → `MTR-1001`).
2. `ValidationHelper.ValidateMobileNumber` → at least 10 digits, digits only.
3. `ValidateAgentAsync(agentId)`:
   - agent missing → `404`
   - user exists but `RoleId != AppConstants.AgentRoleId` (e.g. Admin) → `400`
   - inactive agent → `400`
4. Reject duplicate meter number (`409`).
5. Build `Customer` entity with server-controlled `IsActive = true`, `CreatedAt = DateTime.Now`.
6. Repository inserts; service maps the saved entity to `CustomerResponse`.

```csharp
var clean = Normalise(request);
ValidationHelper.ValidateMobileNumber(clean.MobileNumber);
await ValidateAgentAsync(request.AgentId);

if (await customers.MeterNumberExistsAsync(clean.MeterNumber))
    throw new ConflictException($"A customer with meter number '{clean.MeterNumber}' already exists.");

var customer = new Customer { /* clean fields, AgentId, IsActive = true, CreatedAt = DateTime.Now */ };

Customer created = await customers.AddAsync(customer);
return CustomerResponse.From(created);
```

`ValidateAgentAsync` throws `NotFoundException` when the user does not exist and
`BadRequestException` when the user is not an Agent or is inactive.

**Response (`201 Created`)**

```json
{
  "message": "Customer registered successfully.",
  "error": null,
  "code": 201,
  "data": {
    "id": 1,
    "name": "Asha Sharma",
    "mobileNumber": "9876543210",
    "address": "12 MG Road, Pune",
    "meterNumber": "MTR-1001",
    "agentId": 2,
    "isActive": true,
    "createdAt": "2026-12-29T20:46:28.5397924+05:30"
  }
}
```

---

### 6.3 Update Customer (`PUT /api/Customer/UpdateCustomer/{id}`)

```
CustomerRequest → CustomerController.Update → CustomerService.UpdateAsync
               → load existing customer → validate → CustomerRepository.UpdateAsync
               → SaveChangesAsync → Customers → CustomerResponse
```

Business rules:

1. Load customer by id; missing → `404`.
2. Apply the same normalisation, mobile validation and agent validation as register.
3. Duplicate meter check **excludes the customer's own row**, so keeping the same meter number
   is allowed, but taking another customer's meter number returns `409`.
4. Only editable fields from `CustomerRequest` are copied: `Name`, `MobileNumber`, `Address`,
   `MeterNumber`, `AgentId`. `Id`, `CreatedAt` and `IsActive` come from the existing row.

```csharp
if (await customers.MeterNumberExistsAsync(clean.MeterNumber, excludeCustomerId: id))
    throw new ConflictException(...);

existing.Name = clean.Name;
existing.MobileNumber = clean.MobileNumber;
existing.Address = clean.Address;
existing.MeterNumber = clean.MeterNumber;
existing.AgentId = request.AgentId;

Customer updated = await customers.UpdateAsync(existing);
return CustomerResponse.From(updated);
```

Repository:

```csharp
public async Task<Customer> UpdateAsync(Customer customer)
{
    db.Customers.Update(customer);
    await db.SaveChangesAsync();   // UPDATE Customers SET ... WHERE Id = @Id
    return customer;
}
```

---

### 6.4 Get All Customers (`GET /api/Customer/GetAllCustomer`)

```
GET /api/Customer/GetAllCustomer → CustomerController.GetAll → CustomerService.GetAllAsync
    → CustomerRepository.GetAllAsync → SELECT ... FROM Customers ORDER BY Id
    → List<CustomerResponse>
```

```csharp
public Task<List<Customer>> GetAllAsync()
    => db.Customers.AsNoTracking().OrderBy(c => c.Id).ToListAsync();
```

`AsNoTracking()` is used for read-only queries because EF Core does not need to watch these
entities for changes — queries are faster and use less memory. Returns `200 OK` with the list inside
`data` (`"data": []` if there are no customers):

```json
{ "message": "Customers fetched successfully.", "error": null, "code": 200, "data": [ /* CustomerResponse items */ ] }
```

---

### 6.5 Get Customer By Id (`GET /api/Customer/GetCustomerById/{id}`)

```
GET /api/Customer/GetCustomerById/1 → CustomerController.GetById → CustomerService.GetByIdAsync
    → CustomerRepository.GetByIdAsync → SELECT ... WHERE Id = @Id
    → CustomerResponse (or 404)
```

If the repository returns `null`, the service throws `NotFoundException`, which the middleware
turns into `404 Not Found`:

```json
{ "message": "Resource not found.", "error": "Customer 999 not found.", "code": 404, "data": null }
```

---

### 6.6 Get My Customers — agent id from token (`GET /api/Customer/GetCustomerAgentBy`)

```
GET /api/Customer/GetCustomerAgentBy  +  Authorization: Bearer <agent token>
    → JWT authentication validates signature/issuer/audience/expiry
    → [Authorize(Roles = "agent")] checks the "role" claim
    → CustomerController.GetCustomerAgentBy()
         int agentId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)); // "sub" claim → Users.Id
    → CustomerService.GetCustomerAgentByAsync(agentId)
         → validate agent (exists, RoleId = 2, active)
         → CustomerRepository.GetByAgentAsync(agentId)
    → SELECT ... FROM Customers WHERE AgentId = @AgentId ORDER BY Id
    → List<CustomerResponse> inside ApiResponse
```

There is **no `agentId` in the URL** anymore. The agent id is taken from the signed token, so an
Agent A cannot fetch Agent B's customers by editing the request. Example: Agent 1 logs in, their
token has `"sub": "2"`; calling this endpoint returns only customers where `AgentId = 2`.

Controller:

```csharp
[HttpGet("GetCustomerAgentBy")]
public async Task<ActionResult<ApiResponse>> GetCustomerAgentBy()
{
    string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
    if (!int.TryParse(userId, out int agentId))
        throw new UnauthorizedException("User id is missing from the access token.");

    var list = await _customerService.GetCustomerAgentByAsync(agentId);
    return Ok(ApiResponse.Success(list, "Agent customers fetched successfully."));
}
```

Repository query (unchanged):

```csharp
public Task<List<Customer>> GetByAgentAsync(int agentId)
    => db.Customers.AsNoTracking()
                   .Where(c => c.AgentId == agentId)
                   .OrderBy(c => c.Id)
                   .ToListAsync();
```

Possible results:

| Situation | Status | Envelope |
|---|---|---|
| Agent token, owns customers | `200` | `{ message: "Agent customers fetched successfully.", error: null, code: 200, data: [ ... ] }` |
| Agent token, no customers | `200` | same, `data: []` |
| No token / invalid / expired token | `401` | `{ message: "Unauthorized.", error: "Unauthorized.", code: 401, data: null }` |
| Admin token (`role: "admin"`) | `403` | `{ message: "Forbidden.", error: "Forbidden.", code: 403, data: null }` |
| Agent id in token missing from DB | `404` | `{ message: "Resource not found.", error: "Agent 2 not found.", code: 404, data: null }` |
| Agent exists but was deactivated or is not an Agent | `400` | `{ message: "Bad request.", error: "Agent 2 is inactive.", code: 400, data: null }` |

---

### 6.7 Login — generate JWT access token (`POST /api/User/Login`)

```
LoginRequest (email, password)
   → UserController.Login
   → IUserService → UserService.LoginAsync
        → UserRepository.GetByEmailAsync(email)  (Users JOIN Roles, AsNoTracking)
        → PasswordHasher.Verify(password, user.PasswordHash)
        → check user.IsActive
        → role = user.Role.Name.ToLowerInvariant()  ("agent" / "admin")
        → JwtTokenHelper.GenerateAccessToken(user, role, jwtSettings)
        → LoginResponse.From(user, role, token, expiresAt)
   → ApiResponse.Success(loginResponse, "Login successful.", 200)
```

**Request** (`POST /api/User/Login`, no Authorization header needed)

```json
{
  "email": "agent1@erecharge.in",
  "password": "Agent@123"
}
```

**`Models/DTOs/LoginRequest.cs`**:

```csharp
public class LoginRequest
{
    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [StringLength(200)]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required.")]
    [StringLength(100)]
    public string Password { get; set; } = string.Empty;
}
```

**`Services/UserService.cs` — login logic**:

```csharp
public async Task<LoginResponse> LoginAsync(LoginRequest request)
{
    if (request is null) throw new BadRequestException("Login details are required.");

    string email = ValidationHelper.CleanEmail(request.Email);
    if (email.Length == 0) throw new BadRequestException("Email is required.");
    if (string.IsNullOrWhiteSpace(request.Password))
        throw new BadRequestException("Password is required.");

    // Same error for "email not found" and "wrong password" so we do not reveal which emails exist.
    User? user = await users.GetByEmailAsync(email);
    if (user is null || !PasswordHasher.Verify(request.Password, user.PasswordHash))
        throw new UnauthorizedException("Invalid email or password.");

    if (!user.IsActive)
        throw new UnauthorizedException("User account is inactive.");

    if (user.Role is null)
        throw new InvalidOperationException("User role is not configured.");

    string role = user.Role.Name.ToLowerInvariant();       // "agent" / "admin"
    (string accessToken, DateTime expiresAt) =
        JwtTokenHelper.GenerateAccessToken(user, role, jwtSettings);

    return LoginResponse.From(user, role, accessToken, expiresAt);
}
```

**`Repositories/UserRepository.cs` — login query**:

```csharp
public Task<User?> GetByEmailAsync(string email)
    => db.Users.AsNoTracking()
               .Include(u => u.Role)
               .FirstOrDefaultAsync(u => u.Email == email);
```

**`Models/DTOs/LoginResponse.cs`**:

```csharp
public class LoginResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public string TokenType { get; set; } = "Bearer";
    public DateTime ExpiresAt { get; set; }
    public string Role { get; set; } = string.Empty;
    public UserResponse User { get; set; } = new();

    public static LoginResponse From(User user, string role, string accessToken, DateTime expiresAt) => new()
    {
        AccessToken = accessToken,
        TokenType = "Bearer",
        ExpiresAt = expiresAt,
        Role = role,
        User = UserResponse.From(user)
    };
}
```

**Success response (`200 OK`)** — token shortened here for readability:

```json
{
  "message": "Login successful.",
  "error": null,
  "code": 200,
  "data": {
    "accessToken": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIyIiwicm9sZSI6ImFnZW50IiwiZXhwIjoxNzk4NTYxNTgxfQ.signature",
    "tokenType": "Bearer",
    "expiresAt": "2026-12-29T16:26:21.051126Z",
    "role": "agent",
    "user": {
      "id": 2,
      "name": "Ravi Kumar",
      "email": "agent1@erecharge.in",
      "roleId": 2,
      "isActive": true,
      "createdAt": "2026-12-29T20:55:39.4352442"
    }
  }
}
```

**Using the token** on any protected endpoint:

```http
GET /api/Customer/GetCustomerAgentBy HTTP/1.1
Host: localhost:5137
Authorization: Bearer eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9...
```

**Login failures**

| Situation | Status | `message` | `error` |
|---|---|---|---|
| Wrong password or email not registered | `401` | Unauthorized. | Invalid email or password. |
| Correct password but `IsActive = false` | `401` | Unauthorized. | User account is inactive. |
| Missing/invalid email or missing password | `400` | Validation failed. | field validation message(s) |

Login errors use `UnauthorizedException` (`401`), which the global middleware converts to
`ApiResponse.Fail(401, error: ex.Message)`.

---

## 7. Controllers

Controllers stay thin: they receive the request DTO, call the service, and wrap the returned
`*Response` DTO in `ApiResponse.Success(...)`. They contain **no try/catch** — exceptions simply
bubble up to `ExceptionHandlingMiddleware`, which writes the error envelope.

**`Controllers/CustomerController.cs`** — constructor injection + DTOs + `ApiResponse`:

```csharp
[ApiController]
[Route("api/[controller]")]
public class CustomerController : ControllerBase
{
    private readonly ICustomerService _customerService;

    public CustomerController(ICustomerService customerService)
    {
        _customerService = customerService;
    }

    [HttpPost("RegisterCustomer")]
    public async Task<ActionResult<ApiResponse>> Register([FromBody] CustomerRequest request)
    {
        var created = await _customerService.RegisterAsync(request);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse.Success(created, "Customer registered successfully.", StatusCodes.Status201Created));
    }

    [HttpPut("UpdateCustomer/{id:int}")]
    public async Task<ActionResult<ApiResponse>> Update(int id, [FromBody] CustomerRequest request)
    {
        var updated = await _customerService.UpdateAsync(id, request);
        return Ok(ApiResponse.Success(updated, "Customer updated successfully."));
    }

    [HttpGet("GetAllCustomer")]
    public async Task<ActionResult<ApiResponse>> GetAll()
    {
        var list = await _customerService.GetAllAsync();
        return Ok(ApiResponse.Success(list, "Customers fetched successfully."));
    }

    [HttpGet("GetCustomerById/{id:int}")]
    public async Task<ActionResult<ApiResponse>> GetById(int id)
    {
        var customer = await _customerService.GetByIdAsync(id);
        return Ok(ApiResponse.Success(customer, "Customer fetched successfully."));
    }

    [HttpGet("GetCustomerAgentBy/{agentId:int}")]
    public async Task<ActionResult<ApiResponse>> GetCustomerAgentBy(int agentId)
    {
        var list = await _customerService.GetCustomerAgentByAsync(agentId);
        return Ok(ApiResponse.Success(list, "Agent customers fetched successfully."));
    }
}
```

**`Controllers/UserController.cs`**:

```csharp
[ApiController]
[Route("api/[controller]")]
public class UserController : ControllerBase
{
    private readonly IUserService _userService;

    public UserController(IUserService userService)
    {
        _userService = userService;
    }

    [HttpPost("AddUser")]
    public async Task<ActionResult<ApiResponse>> AddUser([FromBody] AddUserRequest request)
    {
        var created = await _userService.AddUserAsync(request);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse.Success(created, "User added successfully.", StatusCodes.Status201Created));
    }
}
```

The route `{id:int}` constraint ensures a non-numeric id does not match the action; that framework
`404` is still converted to the standard envelope by `UseStatusCodePages`.

---

## 8. Pipeline & Dependency Injection (`Program.cs`)

```csharp
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddScoped<ICustomerRepository, CustomerRepository>();
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IUserService, UserService>();
```

All registrations are **Scoped** (one instance per HTTP request) so the controller, service and
repository share the same `AppDbContext` during one request.

The request pipeline in `Program.cs` is ordered like this:

```csharp
var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.SuppressMapClientErrors = true;                 // let UseStatusCodePages write the envelope
        options.InvalidModelStateResponseFactory = context =>   // validation errors -> ApiResponse(400)
        {
            var errors = context.ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .Where(m => !string.IsNullOrWhiteSpace(m))
                .Distinct()
                .ToList();

            return new BadRequestObjectResult(ApiResponse.Fail(
                StatusCodes.Status400BadRequest,
                "Validation failed.",
                errors.Count > 0 ? string.Join(" ", errors) : "Invalid request data."));
        };
    });

// ... AddSwaggerGen, AddDbContext, AddScoped registrations ...

var app = builder.Build();

app.UseCustomExceptionHandling();          // 1. exceptions -> ApiResponse error envelope

app.UseStatusCodePages(async statusCodeContext =>   // 2. empty 404/405/415 -> ApiResponse error envelope
{
    var response = statusCodeContext.HttpContext.Response;
    await response.WriteAsJsonAsync(ApiResponse.Fail(response.StatusCode));
});

using (var scope = app.Services.CreateScope())      // 3. create database/tables on first run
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
```

`EnsureCreated()` creates the database, tables, unique indexes and FK constraints on first run.

---

## 9. Run and Test

```bash
dotnet run --project E-Recharge --launch-profile http
```

Open **http://localhost:5137/swagger** or run the requests in `E-Recharge/E-Recharge.http`
in order. On a fresh database (IDs start at 1):

1. `POST /api/User/AddUser` with `roleId: 1` (Admin) → `id: 1`
2. `POST /api/User/AddUser` with `roleId: 2` (Agent) → `id: 2`
3. `POST /api/Customer/RegisterCustomer` with `agentId: 2` → `id: 1`
4. `PUT /api/Customer/UpdateCustomer/1`
5. `GET /api/Customer/GetAllCustomer`
6. `GET /api/Customer/GetCustomerById/1`
7. `GET /api/Customer/GetCustomerAgentBy/2`

### Expected HTTP responses

Every body below has the shape `{ "message": ..., "error": ..., "code": ..., "data": ... }`.

| Scenario | Status | `message` | `error` | `data` |
|---|---|---|---|---|
| Add user | `201` | User added successfully. | `null` | `UserResponse` (no `passwordHash`) |
| Add user, duplicate email | `409` | Conflict. | A user with email '...' already exists. | `null` |
| Add user, `roleId` outside 1–2 / short password / missing name / bad email | `400` | Validation failed. | joined field error messages | `null` |
| Add customer | `201` | Customer registered successfully. | `null` | `CustomerResponse` with generated `id` |
| Add customer, duplicate meter | `409` | Conflict. | A customer with meter number '...' already exists. | `null` |
| Add customer under Admin user / inactive agent | `400` | Bad request. | User 1 is not an Agent. | `null` |
| Add customer under missing agent | `404` | Resource not found. | Agent 999 not found. | `null` |
| Mobile number not 10+ digits | `400` | Bad request. | Mobile number must contain at least 10 digits. | `null` |
| Update customer | `200` | Customer updated successfully. | `null` | updated `CustomerResponse` |
| Update non-existent customer | `404` | Resource not found. | Customer 999 not found. | `null` |
| Update to another customer's meter | `409` | Conflict. | A customer with meter number '...' already exists. | `null` |
| Get all | `200` | Customers fetched successfully. | `null` | array of `CustomerResponse` |
| Get by id | `200` / `404` | Customer fetched successfully. / Resource not found. | `null` / Customer 999 not found. | customer / `null` |
| Get by agent id | `200` / `404` / `400` | Agent customers fetched successfully. / Resource not found. / Bad request. | `null` / Agent 999 not found. / User 1 is not an Agent. | array / `null` / `null` |
| Unknown route or non-numeric id | `404` | Resource not found. | Resource not found. | `null` |
| Wrong HTTP method (e.g. `DELETE` on a `POST` route) | `405` | Method not allowed. | Method not allowed. | `null` |
| Unsupported `Content-Type` | `415` | Unsupported media type. | Unsupported media type. | `null` |
| Malformed or empty JSON body | `400` | Validation failed. | parser / body-required error text | `null` |

Sample error responses:

```json
{ "message": "Resource not found.", "error": "Customer 999 not found.", "code": 404, "data": null }
```

```json
{ "message": "Conflict.", "error": "A customer with meter number 'MTR-1001' already exists.", "code": 409, "data": null }
```

```json
{ "message": "Validation failed.", "error": "Name is required. Enter a valid email address.", "code": 400, "data": null }
```

```json
{ "message": "Method not allowed.", "error": "Method not allowed.", "code": 405, "data": null }
```

### Verify in SQL Server

```sql
SELECT Id, Name, Email, PasswordHash, RoleId, IsActive FROM ERechargeCustomerDb.dbo.Users;
SELECT Id, Name, MobileNumber, MeterNumber, AgentId, IsActive FROM ERechargeCustomerDb.dbo.Customers;
SELECT * FROM ERechargeCustomerDb.dbo.Roles;   -- Admin, Agent
```

Or with `sqlcmd`:

```bash
sqlcmd -S .\SQLEXPRESS -E -d ERechargeCustomerDb -Q "SELECT Id, Name, Email, RoleId FROM dbo.Users; SELECT Id, Name, MeterNumber, AgentId FROM dbo.Customers;"
```

---

## 10. Viva Questions & Short Answers

1. **Why do we use interfaces (`ICustomerService`, `ICustomerRepository`, ...)?**
   The controller depends on `ICustomerService`, not on the concrete class. Dependency Injection
   supplies `CustomerService` at runtime. This keeps layers loosely coupled and allows swapping
   in a fake implementation for unit tests without changing the controller.

2. **What is the difference between the Service and the Repository?**
   Repository only performs database operations (`AddAsync`, `UpdateAsync`, `GetAllAsync`, ...) on
   entities. Service contains the business rules: normalising input, validating the mobile number,
   checking that `AgentId` is an active Agent, rejecting duplicate email/meter number, calling
   `PasswordHasher.Hash` for the password, mapping entities ↔ DTOs, and throwing custom exceptions
   (`BadRequestException`, `NotFoundException`, `ConflictException`) when a rule fails.

3. **Why do we use DTOs instead of accepting/returning the entity directly?**
   DTOs define exactly what the API accepts and returns. `CustomerRequest` prevents clients from
   setting `Id`, `IsActive` or `CreatedAt`; `AddUserRequest` accepts a plain password while the
   entity stores only `PasswordHash`; `UserResponse` never exposes the hash; `CustomerResponse`
   keeps the response shape stable even if the DB schema changes.

4. **Do DTOs create database tables?**
   No. Only classes registered as `DbSet<T>` or configured with `modelBuilder.Entity<T>()` in
   `OnModelCreating` become tables. Only `Customer`, `User` and `Role` are configured, so only
   `Customers`, `Users` and `Roles` exist in SQL Server. DTOs in `Models/DTOs` are plain classes
   used at the API boundary.

5. **Why a separate `Helpers` folder? What is in it?**
   To keep reusable, cross-cutting logic out of individual services:
   - `PasswordHasher` — `Hash` (and `Verify` for future login) using PBKDF2-SHA256.
   - `ValidationHelper` — trim/clean text, validate mobile number and password length.
   - `AppConstants` — `AdminRoleId = 1`, `AgentRoleId = 2` instead of magic numbers.
   - `ExceptionHandlingMiddleware` — the global error handler registered in `Program.cs`.
   This avoids duplication and makes the service methods read like business steps.

6. **Where is SQL injection prevented?**
   EF Core always generates parameterised SQL, e.g.
   `WHERE [c].[AgentId] = @__agentId_0`, so user input is never concatenated into SQL.

7. **How is the password stored?**
   `PasswordHasher.Hash` uses PBKDF2-SHA256 with a random 16-byte salt and 100,000 iterations,
   stored as `pbkdf2$100000$<salt>$<hash>`. `PasswordHasher.Verify` recomputes the hash with the
   same salt and compares using `CryptographicOperations.FixedTimeEquals` to prevent timing attacks.

8. **What does `[JsonIgnore]` on `User.PasswordHash`, `User.Role` and `Role.Users` do?**
   Even though responses now use `UserResponse`, the entity attributes are a second safety net:
   `PasswordHash` can never leak if a `User` entity is serialized, and ignoring navigations prevents
   circular JSON (`User → Role → Users → ...`). EF Core still uses the navigation properties.

9. **Why is `AgentId` on `Customer` a foreign key to `Users` and not a separate `Agents` table?**
   Admins and Agents share the same login table (`Users`) and are distinguished by `RoleId`.
   A customer's agent is simply a user with `RoleId = AppConstants.AgentRoleId` (2); the service
   enforces that the referenced user is actually an active Agent (not an Admin).

10. **How do you enforce "a customer belongs to one agent"?**
    `Customers.AgentId` is a single `int` FK (non-nullable) to `Users.Id` with `DeleteBehavior.Restrict`,
    so every customer must reference exactly one user, and an agent with customers cannot be deleted
    by accident. `GetCustomerAgentBy/{agentId}` returns only rows with that `AgentId`.

11. **Why does update sometimes keep the same meter number, but reject others?**
    `MeterNumberExistsAsync(meterNumber, excludeCustomerId: id)` ignores the row being updated, so
    saving a customer with its own existing meter number works, while using another customer's
    meter number returns `409`.

12. **What is `AsNoTracking()` and why use it on GET queries?**
    It tells EF Core not to keep the loaded entities in the change tracker. Read-only queries are
    faster and use less memory because no update tracking is needed.

13. **What happens if two requests try to register the same meter number or email at the same time?**
    The service check gives a friendly `409`, and the database unique indexes on
    `Customers.MeterNumber` and `Users.Email` still enforce uniqueness if both requests pass the
    check simultaneously. The middleware maps `DbUpdateException` to `409 Conflict` as a safety net.

14. **Why `AddScoped` for services and repositories?**
    `AddDbContext` registers `AppDbContext` as Scoped (one per request). All classes that depend on
    it are also Scoped, so the whole request pipeline shares one context and one database connection.

15. **Why does `GetCustomerAgentBy` return `400` for a user who is an Admin?**
    The route is specifically "customers of an Agent". If the supplied user id exists but is not an
    Agent (`RoleId != 2`), that is invalid input (`400`). If the id does not exist at all, it is `404`.

16. **EnsureCreated vs Migrations?**
    `EnsureCreated()` creates the schema directly from the current model; it is simple for demos and
    does not track changes. Migrations (`Migrations/` folder) store versioned schema changes and
    are used with `db.Database.Migrate()` / `dotnet ef database update`. Use one approach per
    database; do not point Migrations at a database that was created by `EnsureCreated()` without
    dropping it first.

17. **What is custom exception handling and why use it?**
    Instead of throwing generic exceptions (`KeyNotFoundException`, `ArgumentException`, ...) and
    mapping them in many places, the project defines its own exception hierarchy:
    `AppException` (base, holds `StatusCode`) → `BadRequestException` (400), `NotFoundException`
    (404), `ConflictException` (409). Services throw the meaningful exception; one middleware
    catches `AppException` and writes the correct status code and error envelope. This removes
    repetitive try/catch blocks from controllers, keeps services free of HTTP types, and gives
    every error a consistent JSON format.

18. **What is `ApiResponse` and why return it from every endpoint?**
    `ApiResponse` is a DTO with `Message`, `Error`, `Code`, `Data`. Success uses
    `ApiResponse.Success(data, message, code)` (`error = null`, `data` filled); failure uses
    `ApiResponse.Fail(code, message, error)` (`data = null`, `error` filled). Returning the same
    envelope for all responses makes the client's job simple: it always parses one shape and checks
    `code`/`error`, instead of handling completely different JSON for success and failure.
    `ApiResponse` is a DTO, never an EF entity, so it does not create a table.

19. **How does the middleware convert an exception into the response?**
    `ExceptionHandlingMiddleware` is registered with `app.UseCustomExceptionHandling()` before
    `MapControllers()`. Its `InvokeAsync` calls `await next(context)` inside `try/catch`. When a
    controller/service throws, the matching `catch` builds `ApiResponse.Fail(...)`, clears any
    partial response (`Response.Clear()`), sets `StatusCode` and `ContentType = "application/json"`,
    and writes the JSON. Catch order is specific to general: `AppException` → `DbUpdateException`
    → `Exception`. Unexpected `500` errors are logged with `ILogger` but the client only sees a
    generic message (no stack trace or database details leaked).

20. **Do 404 (unknown route), 405 (wrong verb) and 415 (wrong Content-Type) also return the envelope?**
    Yes. Those errors are produced by the framework before/without a controller, so they skip the
    controller's `ApiResponse.Success` and the exception middleware. The project sets
    `SuppressMapClientErrors = true` (so MVC does not emit default `ProblemDetails`) and registers
    `app.UseStatusCodePages(...)`, which writes `ApiResponse.Fail(response.StatusCode)` whenever a
    response ends with an error status and an empty body. Model-validation/bad-JSON errors are
    handled separately by `InvalidModelStateResponseFactory`, which also returns an `ApiResponse`.
    Result: success, business errors, validation errors and framework errors all use
    `{ message, error, code, data }`.

21. **Why is the exception middleware registered first, and what happens if the response already started?**
    Middleware runs in registration order, so registering exception handling first means it wraps
    every later middleware/endpoint: any exception thrown downstream is caught. `WriteErrorAsync`
    checks `context.Response.HasStarted` and returns if headers/body were already sent, because an
    HTTP response cannot be rewritten once streaming has begun.

---

## 11. Possible Next Steps (same structure, keep it simple)

| Requirement | Where it would go |
|---|---|
| Login (Admin / Agent) | `AuthController` → `AuthService` → `UserRepository` (use `PasswordHasher.Verify`, issue JWT) |
| Agent sees only own customers | Read agent id from JWT and pass it to `GetCustomerAgentByAsync` |
| Cash top-up / online gateway callback | `TopUpController` → `TopUpService` → ledger + customer repositories |
| Meter reading & slab tariff | `MeterReadingController` → `MeterBillingService` → reading + ledger repositories |
| Low-balance flags | Derived from balance: `< ₹50` → warning, `<= ₹0` → disconnection |

Each new feature simply adds an entity model (if a new table is needed), DTOs, a repository
interface + implementation, a service interface + implementation, and a controller — without
changing the existing layers.
