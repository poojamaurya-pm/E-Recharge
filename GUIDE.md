# E-Recharge API — Complete Project Guide

E-Recharge is an **ASP.NET Core 8 Web API** for a prepaid electricity recharge/wallet system. It manages Admin, Agent, and Customer accounts; lets Admin/Agents register and manage customers; lets Customers top up their wallet online; lets Agents/Admin add cash top-ups; records meter readings and charges electricity usage with a monthly tiered tariff; and provides a wallet balance, low-balance flag, and date-range statement for each customer.

All data is stored in **SQL Server**. Repository database operations use **Dapper**; **Entity Framework Core 8** is kept only for database migrations. Authentication and authorization use **JWT Bearer tokens** with role-based access control.

---

## 1. What the website/API does

The website is the backend API for three kinds of users:

| Role | Who they are | What they can do |
|---|---|---|
| **Admin** | System administrator (`Roles.Id = 1`) | Log in, add Agents, register/update customers for any Agent, view all customers, add cash top-ups for any customer, view any customer's balance and statement. |
| **Agent** | Field/collection agent (`Roles.Id = 2`) | Log in, register customers under their own account, view/update only their own customers, add cash top-ups only for their own customers, view balance and statement only for their own customers. |
| **Customer** | Electricity customer (stored in `Customers`, not `Users`) | Log in with mobile number + meter number, top up their own wallet online. |

Main business flows:

1. **Customer & Agent management** — each customer belongs to exactly one Agent. Agents cannot see or manage another Agent's customers; Admin sees and manages everything.
2. **Online top-up** — a logged-in Customer calls the simulated payment-success endpoint and their wallet is credited.
3. **Cash top-up** — an Agent tops up their own customer's wallet; an Admin can top up any customer's wallet.
4. **Meter reading & billing** — a simulated meter sends its cumulative kWh reading. The API calculates units used since the previous reading, applies the monthly tiered tariff, records the reading, and deducts the charge from the customer's wallet.
5. **Balance, statement & low-balance flags** — current balance is derived from the wallet ledger. Balance below ₹50 is flagged `Warning`; balance at ₹0 or below is flagged `Disconnection`. A statement of top-ups and charges can be fetched for any inclusive date range.

---

## 2. Requirements coverage

| Requirement | Implemented behaviour |
|---|---|
| Every customer belongs to one Agent | `Customer.AgentId` is a required FK to `Users.Id`; service validates that the user exists, is active, and has `RoleId = 2` (Agent). |
| Agent sees/manages only own customers | Agent ID always comes from the JWT (`sub` claim), never trusted from the body. Another Agent's customer returns `403`. `GetCustomerAgentBy` returns only the token's Agent customers. |
| Admin sees everything | Admin can list all customers, view/update any customer, reassign a customer's `agentId`, and view any customer's balance/statement. |
| Admin can add Agents and customers | `POST /api/User/AddAgent` (Admin only) and `POST /api/Customer/RegisterCustomer` (Admin assigns `agentId`). |
| Admin/Agent login | `POST /api/User/Login` verifies email + PBKDF2 password hash and returns a JWT with role `admin` or `agent`. |
| Customer login | `POST /api/Customer/Login` verifies mobile number + meter number and returns a JWT with role `customer`. |
| Online top-up (simulated gateway) | `POST /api/Recharge/OnlineTopUp` (Customer token only) credits the logged-in customer's wallet. Duplicate `paymentReference` returns `409`. |
| Cash top-up | `POST /api/Recharge/CashTopUp` (Agent/Admin). Agent can top up only own customer; Admin can top up any customer. |
| Meter sends total reading in kWh | `POST /api/Recharge/MeterReading` accepts `meterNumber` and cumulative `reading`. First reading is a baseline (0 units, 0 charge); later readings charge `current - previous`. A lower reading is rejected with `400`. |
| Tariff per calendar month | First 100 units ₹3/unit; units 101–300 ₹5/unit; above 300 units ₹7/unit. Monthly usage is summed per calendar month so slabs reset each month. |
| Balance & statement for any date range | `GET /api/Recharge/BalanceAndStatement` returns current balance, balance status, and transactions between `fromDate` and `toDate` (inclusive, both optional). |
| Low balance warning below ₹50 | `balance < 50` and `balance > 0` → `Warning`. |
| Disconnection at ₹0 or below | `balance <= 0` → `Disconnection`. |

---

## 3. Technology stack

- **.NET 8 / ASP.NET Core 8 Web API**
- **Dapper 2.1.89** with **Microsoft.Data.SqlClient** for repository database operations
- **Entity Framework Core 8** with SQL Server provider — used **only for migrations**
- **SQL Server Express** (`.\SQLEXPRESS`), database `ERechargeCustomerDb`
- **JWT Bearer authentication** (`Microsoft.AspNetCore.Authentication.JwtBearer`)
- **Swagger / OpenAPI** (`Swashbuckle.AspNetCore`)
- **DataAnnotations** for request validation
- **PBKDF2-SHA256** password hashing (`PasswordHasher`)

Config lives in `E-Recharge/appsettings.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=.\\SQLEXPRESS;Database=ERechargeCustomerDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True"
  },
  "Jwt": {
    "Key": "ERecharge-Super-Secret-JWT-Signing-Key-Change-This-In-Production-2026!",
    "Issuer": "ERechargeAPI",
    "Audience": "ERechargeClients",
    "ExpiryMinutes": 60
  }
}
```

> Change the JWT key and use a secure connection string in any real deployment.

---

## 4. Architecture

### Request flow

```text
HTTP request + JSON body + Authorization: Bearer <JWT>
   |
   v
ExceptionHandlingMiddleware  (converts exceptions to ApiResponse)
   |
   v
Status code pages            (wraps framework 401/403/404/405/415 in ApiResponse)
   |
   v
JWT authentication + [Authorize(Roles = "...")]
   |
   v
Controller
   |-- POST / PUT --> IService --> Service --> IRepository --> Repository (Dapper) --> SQL Server
   |-- GET         --> IRepository --> Repository (Dapper) --> SQL Server
   |
   v
DTO mapped to ApiResponse { message, error, code, data }
```

Two layer rules are preserved across the project:

- **GET APIs:** `Controller → IRepository → Repository (Dapper) → SQL Server` (no service layer).
- **POST / PUT APIs:** `Controller → IService → Service → IRepository → Repository (Dapper) → SQL Server`.

### Data access (Dapper)

- Each repository injects `IDbConnection`, registered scoped in `Program.cs` as a `SqlConnection` built from `ConnectionStrings:DefaultConnection`.
- SQL is written explicitly in the repository classes using Dapper methods: `QueryAsync` / `QueryFirstOrDefaultAsync` for reads, `ExecuteAsync` for updates, and `ExecuteScalarAsync` for `OUTPUT INSERTED.Id` inserts, `EXISTS` checks and aggregates.
- `RechargeRepository.AddReadingAsync` opens a Dapper transaction (`BeginTransaction`) so the `MeterReadings` row and its optional wallet-charge `WalletTransactions` row commit or roll back together.
- DateTime parameters are passed as `DbType.DateTime2` so the `datetime2` columns keep full precision.
- `ExceptionHandlingMiddleware` catches SQL Server constraint errors (`SqlException` numbers `2601`, `2627`, `547`) and returns `409 Conflict` in the standard envelope.
- `AppDbContext` is still present so `dotnet ef database update` can build/apply migrations; it is never used by repositories at runtime.

### Folder structure (`E-Recharge/`)

```text
E-Recharge/
├── Controllers/
│   ├── CustomerController.cs
│   ├── RechargeController.cs
│   └── UserController.cs
├── Data/
│   └── AppDbContext.cs              # EF Core model used only for migrations
├── Exceptions/
│   ├── AppException.cs
│   ├── BadRequestException.cs
│   ├── ConflictException.cs
│   ├── ForbiddenException.cs
│   ├── NotFoundException.cs
│   └── UnauthorizedException.cs
├── Helpers/
│   ├── AppConstants.cs
│   ├── CurrentUserHelper.cs
│   ├── ExceptionHandlingMiddleware.cs
│   ├── JwtSettings.cs
│   ├── JwtTokenHelper.cs
│   ├── PasswordHasher.cs
│   ├── ValidationHelper.cs
│   └── WalletHelper.cs
├── Migrations/
│   ├── 20261229151203_AddUserCustomerAndRoleTables.cs
│   ├── 20261230054652_AddTrnactiontables.cs
│   └── AppDbContextModelSnapshot.cs
├── Models/
│   ├── Customer.cs
│   ├── MeterReading.cs
│   ├── Role.cs
│   ├── User.cs
│   ├── WalletTransaction.cs
│   └── DTOs/
│       ├── AddAgentRequest.cs
│       ├── AddUserRequest.cs
│       ├── ApiResponse.cs
│       ├── BalanceAndStatementResponse.cs
│       ├── CashTopUpRequest.cs
│       ├── CustomerLoginRequest.cs
│       ├── CustomerLoginResponse.cs
│       ├── CustomerRequest.cs
│       ├── CustomerResponse.cs
│       ├── LoginRequest.cs
│       ├── LoginResponse.cs
│       ├── MeterReadingRequest.cs
│       ├── MeterReadingResponse.cs
│       ├── OnlineTopUpRequest.cs
│       ├── TopUpResponse.cs
│       ├── UserResponse.cs
│       ├── WalletTransactionResponse.cs
│       └── ...
├── Repositories/
│   ├── CustomerRepository.cs
│   ├── RechargeRepository.cs
│   ├── UserRepository.cs
│   └── IRepository/
│       ├── ICustomerRepository.cs
│       ├── IRechargeRepository.cs
│       └── IUserRepository.cs
├── Services/
│   ├── CustomerService.cs
│   ├── RechargeService.cs
│   ├── UserService.cs
│   └── IService/
│       ├── ICustomerService.cs
│       ├── IRechargeService.cs
│       └── IUserService.cs
├── Program.cs
├── appsettings.json
└── E-Recharge.http
```

### Dependency Injection (`Program.cs`)

```csharp
// Dapper connection for repositories
builder.Services.AddScoped<IDbConnection>(_ => new SqlConnection(connectionString));

// AppDbContext is registered only for EF Core migrations
builder.Services.AddDbContext<AppDbContext>(options => options.UseSqlServer(connectionString));

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CurrentUserHelper>();
builder.Services.AddScoped<ICustomerRepository, CustomerRepository>();
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IRechargeRepository, RechargeRepository>();
builder.Services.AddScoped<IRechargeService, RechargeService>();
builder.Services.AddSingleton(jwtSettings);
```

---

## 5. Authentication and authorization

### Admin/Agent JWT (`POST /api/User/Login`)

The token contains:

| Claim | Meaning |
|---|---|
| `sub` | `Users.Id` (mapped to `ClaimTypes.NameIdentifier`) |
| `email` | User email |
| `unique_name` | User name |
| `jti` | Unique token id |
| `role` | Lowercase role: `"admin"` or `"agent"` |

### Customer JWT (`POST /api/Customer/Login`)

| Claim | Meaning |
|---|---|
| `sub` | `Customers.Id` |
| `unique_name` | Customer name |
| `role` | `"customer"` |
| `jti` | Unique token id |
| `mobile_number` | Customer mobile number |
| `meter_number` | Customer meter number |

Protected endpoints expect:

```http
Authorization: Bearer <accessToken>
```

`CurrentUserHelper` reads the logged-in id (`ClaimTypes.NameIdentifier`) and role (`User.IsInRole("admin")`) from the request's JWT using `IHttpContextAccessor`. Services and controllers use it for ownership and admin checks.

### Role access matrix

| Endpoint | Method | Route | Anonymous | Customer | Agent | Admin |
|---|---|---|---:|---:|---:|---:|
| AddUser | POST | `/api/User/AddUser` | ✅ | ✅ | ✅ | ✅ |
| AddAgent | POST | `/api/User/AddAgent` | ❌ 401 | ❌ 403 | ❌ 403 | ✅ |
| Login (Admin/Agent) | POST | `/api/User/Login` | ✅ | – | – | – |
| Customer Login | POST | `/api/Customer/Login` | ✅ | – | – | – |
| RegisterCustomer | POST | `/api/Customer/RegisterCustomer` | ❌ 401 | ❌ 403 | ✅ own token id | ✅ `agentId` required |
| UpdateCustomer | PUT | `/api/Customer/UpdateCustomer/{id}` | ❌ 401 | ❌ 403 | ✅ own only; body `agentId` ignored | ✅ any; may reassign |
| GetAllCustomer | GET | `/api/Customer/GetAllCustomer` | ❌ 401 | ❌ 403 | ❌ 403 | ✅ |
| GetCustomerById | GET | `/api/Customer/GetCustomerById/{id}` | ❌ 401 | ❌ 403 | ✅ own only | ✅ any |
| GetCustomerAgentBy | GET | `/api/Customer/GetCustomerAgentBy` | ❌ 401 | ❌ 403 | ✅ own list only | ❌ 403 |
| OnlineTopUp | POST | `/api/Recharge/OnlineTopUp` | ❌ 401 | ✅ self only | ❌ 403 | ❌ 403 |
| CashTopUp | POST | `/api/Recharge/CashTopUp` | ❌ 401 | ❌ 403 | ✅ own customer | ✅ any customer |
| MeterReading | POST | `/api/Recharge/MeterReading` | ✅ | ✅ | ✅ | ✅ |
| BalanceAndStatement | GET | `/api/Recharge/BalanceAndStatement` | ❌ 401 | ❌ 403 | ✅ own customer | ✅ any customer |

Notes:

- Missing/invalid/expired token → `401 Unauthorized`.
- Valid token but wrong role → `403 Forbidden`.
- Ownership violations inside controllers/services throw `ForbiddenException` → `403` with a specific message (e.g. `"You can only view your own customers."`).

---

## 6. Business rules

### 6.1 Customers and Agents

- `Customer.AgentId` is required and must reference an existing, active user with `RoleId = 2`.
- **Admin** must send `agentId` when registering/updating a customer; this lets Admin assign/reassign customers.
- **Agent** always creates/updates customers under their own `Users.Id` taken from the JWT; any `agentId` in the body is ignored.
- Meter numbers are trimmed and upper-cased before saving/searching. Meter number must be unique (`409` on duplicate).
- Mobile numbers must contain at least 10 digits and only digits.
- Customer login requires an existing active customer with matching mobile number and meter number.

### 6.2 Wallet ledger

A customer's wallet is represented by rows in `WalletTransactions`:

- `Type = "TopUp"` — positive `Amount`
- `Type = "Charge"` — negative `Amount`
- `Source = "Online"`, `"Cash"`, or `"MeterReading"`
- `ReferenceNumber` is unique (payment gateway reference for online; generated `CASH-...` / `MTR-...` for cash/meter charges)
- `UnitsConsumed` is stored for meter charges

Current balance = **sum of all `Amount` values** for the customer. There is no separate balance column, so the ledger is the single source of truth.

### 6.3 Online top-up

- Requires a valid **Customer** token. The customer id comes from `sub`.
- Request: `{ "amount": 500, "paymentReference": "PAY-001" }`.
- `amount` must be `> 0`; `paymentReference` is required and must be unique.
- Duplicate `paymentReference` → `409 Conflict`, no double credit.
- Creates a `TopUp`/`Online` wallet transaction and returns the new balance and status.

### 6.4 Cash top-up

- Requires **Agent** or **Admin** token.
- Request: `{ "customerId": 1, "amount": 100 }`.
- Agent: customer must exist and `customer.AgentId` must equal the token user id; otherwise `403`.
- Admin: can top up any existing customer.
- Creates a `TopUp`/`Cash` transaction with generated reference `CASH-<guid>`.

### 6.5 Meter readings and tariff

- `MeterReading` request is anonymous (simulated meter): `{ "meterNumber": "MTR-1001", "reading": 1250 }`.
- Meter numbers are trimmed/upper-cased. Reading cannot be negative.
- **First reading** for a customer is stored as a baseline: `previousReading = null`, `unitsConsumed = 0`, `amountCharged = 0`, no wallet charge.
- **Later readings**: `unitsConsumed = currentReading - previousReading`. If the new reading is lower than the previous reading → `400`.
- **Monthly tariff** is computed on cumulative units for the **current calendar month** (based on `ReadingDate` of `MeterReadings`):

| Units in the calendar month | Rate |
|---|---|
| First 100 units | ₹3 per unit |
| Units 101–300 | ₹5 per unit |
| Above 300 units | ₹7 per unit |

The charge for a reading is:

```text
tieredCharge(monthlyUnitsBefore + unitsConsumed) - tieredCharge(monthlyUnitsBefore)
```

rounded to 2 decimal places. This means that if a customer has already used 80 units this month and the next reading consumes 50 units, the first 20 units are charged at ₹3 and the remaining 30 at ₹5:

```text
80 -> 130 units: (100 × 3 + 30 × 5) − (80 × 3) = 450 − 240 = ₹210
```

Tiers reset automatically when the calendar month changes, because only readings in the current month are summed. A reading and its wallet charge are saved together in one `SaveChanges` call (single transaction).

Example for one calendar month:

| Units consumed in month | Calculation | Charge |
|---|---|---:|
| 100 | 100 × 3 | ₹300 |
| 300 | 100 × 3 + 200 × 5 | ₹1,300 |
| 450 | 100 × 3 + 200 × 5 + 150 × 7 | ₹2,350 |

### 6.6 Balance, statement, and low-balance flags

`GET /api/Recharge/BalanceAndStatement?customerId=1&fromDate=2026-12-01&toDate=2026-12-31`

- `customerId` is required and must be `> 0`.
- `fromDate` and `toDate` are optional; filtering is inclusive of both days (`fromDate` from 00:00, `toDate` through end of day).
- `fromDate > toDate` → `400`.
- Admin can view any customer; Agent can view only own customers (`403` otherwise); missing customer → `404`.
- Current balance is always the full ledger balance (not a balance "as of" `toDate`).
- Statement entries are ordered by `CreatedAt` then `Id`.

Low-balance status (also returned by top-up and meter-reading responses):

| Balance | `balanceStatus` | Meaning |
|---|---|---|
| `>= 50` | `Normal` | Healthy balance |
| `0 < balance < 50` | `Warning` | Low balance warning |
| `<= 0` | `Disconnection` | Disconnection flag |

---

## 7. Database design

### Tables

#### `Roles`
| Column | Type | Notes |
|---|---|---|
| `Id` | `int` | PK; seeded `1 = Admin`, `2 = Agent` |
| `Name` | `nvarchar(20)` | Required, unique |

#### `Users` (Admin and Agent accounts)
| Column | Type | Notes |
|---|---|---|
| `Id` | `int` identity | PK |
| `Name` | `nvarchar(100)` | Required |
| `Email` | `nvarchar(200)` | Required, unique |
| `PasswordHash` | `nvarchar(400)` | PBKDF2 hash, never plain password |
| `RoleId` | `int` | FK → `Roles.Id` (Restrict) |
| `IsActive` | `bit` | Default `true` |
| `CreatedAt` | `datetime2` | Default `SYSDATETIME()` |

#### `Customers`
| Column | Type | Notes |
|---|---|---|
| `Id` | `int` identity | PK |
| `Name` | `nvarchar(100)` | Required |
| `MobileNumber` | `nvarchar(15)` | Required |
| `Address` | `nvarchar(300)` | Required |
| `MeterNumber` | `nvarchar(50)` | Required, unique |
| `AgentId` | `int` | FK → `Users.Id` (Restrict) |
| `IsActive` | `bit` | Default `true` |
| `CreatedAt` | `datetime2` | Default `SYSDATETIME()` |

#### `MeterReadings`
| Column | Type | Notes |
|---|---|---|
| `Id` | `int` identity | PK |
| `CustomerId` | `int` | FK → `Customers.Id` (Restrict), indexed |
| `PreviousReading` | `decimal(18,3)` | Null for first/baseline reading |
| `CurrentReading` | `decimal(18,3)` | Total meter reading kWh |
| `UnitsConsumed` | `decimal(18,3)` | `CurrentReading - PreviousReading` (0 for first) |
| `AmountCharged` | `decimal(18,2)` | Tariff charge for this reading |
| `ReadingDate` | `datetime2` | Default `SYSDATETIME()` |

#### `WalletTransactions`
| Column | Type | Notes |
|---|---|---|
| `Id` | `int` identity | PK |
| `CustomerId` | `int` | FK → `Customers.Id` (Restrict), indexed |
| `Type` | `nvarchar(20)` | `TopUp` or `Charge` |
| `Source` | `nvarchar(20)` | `Online`, `Cash`, or `MeterReading` |
| `Amount` | `decimal(18,2)` | Signed: positive for top-up, negative for charge |
| `UnitsConsumed` | `decimal(18,3)` | Null unless meter charge |
| `ReferenceNumber` | `nvarchar(100)` | Required, unique |
| `Description` | `nvarchar(300)` | Optional |
| `CreatedAt` | `datetime2` | Default `SYSDATETIME()` |

### Relationships

```text
Roles (1) ─────< Users (many)                 Users.RoleId → Roles.Id
Users (1) ─────< Customers (many)             Customers.AgentId → Users.Id
Customers (1) ─< MeterReadings (many)         MeterReadings.CustomerId → Customers.Id
Customers (1) ─< WalletTransactions (many)    WalletTransactions.CustomerId → Customers.Id
```

All foreign keys use `DeleteBehavior.Restrict`. Navigation properties (`Customer.Agent`, `MeterReading.Customer`, `WalletTransaction.Customer`) are marked `[JsonIgnore]`; API responses always use flat DTOs.

### Schema creation and migrations

The database schema is created and updated **only by EF Core migrations** (`dotnet ef database update`). The API startup does not create or patch tables; no automatic schema initializer is used. `AppDbContext` exists solely to define the migration model — runtime database operations in repositories use Dapper.

Run migrations from the repository root:

```bash
dotnet ef database update --project E-Recharge
```

Migrations present in `Migrations/`:

1. `20261229151203_AddUserCustomerAndRoleTables` — creates `Roles` (with seeded Admin/Agent rows), `Users`, and `Customers`, plus unique indexes and relationships.
2. `20261230054652_AddTrnactiontables` — creates `MeterReadings` and `WalletTransactions` (with unique index on `ReferenceNumber`).

Existing database `ERechargeCustomerDb` was originally created before `__EFMigrationsHistory` was populated, so EF tried to recreate the existing `Roles` table. The history rows for the existing baseline migrations were inserted, then `dotnet ef database update --project E-Recharge --no-build` applied `AddTrnactiontables`. Existing users, customers, and roles were preserved. Running `dotnet ef database update` again reports that the database is already up to date.

> The Bills module was removed because it is not part of the final requirements. If an older database still has the leftover `dbo.Bills` table and its `AddBillsTable` history row, they can be removed manually if desired; new databases created from the current migrations will not include `Bills`.

---

## 8. Standard response envelope and errors

Every response — success or failure — has this JSON shape:

```json
{
  "message": "Human-readable result summary",
  "error": null,
  "code": 200,
  "data": { }
}
```

- `message` — short result description.
- `error` — `null` on success; error reason on failure.
- `code` — HTTP status code (also the HTTP response status).
- `data` — payload on success; `null` on failure.

Error mapping:

| Situation | Status | `message` / `error` |
|---|---:|---|
| Validation failure (DataAnnotations / bad JSON) | 400 | `Validation failed.` / joined field errors |
| `BadRequestException` (business validation) | 400 | `Bad request.` / specific reason |
| `UnauthorizedException` | 401 | `Unauthorized.` / specific reason |
| Missing/invalid/expired JWT | 401 | `Unauthorized.` |
| `ForbiddenException` (ownership) | 403 | `Forbidden.` / specific reason |
| Wrong role from `[Authorize]` | 403 | `Forbidden.` |
| `NotFoundException` | 404 | `Resource not found.` / specific reason |
| `ConflictException` (duplicate) | 409 | `Conflict.` / specific reason |
| DB unique/FK constraint (`DbUpdateException`) | 409 | `Conflict.` / `The request conflicts with an existing record.` |
| Unknown route / wrong HTTP method / unsupported content type | 404 / 405 / 415 | Default status message |
| Unexpected exception | 500 | `Server error.` / `An unexpected error occurred.` |

`ExceptionHandlingMiddleware` handles application exceptions; `UseStatusCodePages` wraps framework errors; `InvalidModelStateResponseFactory` wraps model-validation errors.

---

## 9. API reference

### 9.1 User APIs (`/api/User`)

#### `POST /api/User/Login` — Anonymous
Login for Admin/Agent accounts.

```json
{ "email": "admin@erecharge.in", "password": "Admin@123" }
```

Success `200`:

```json
{
  "message": "Login successful.",
  "error": null,
  "code": 200,
  "data": {
    "accessToken": "eyJhbGciOi...",
    "tokenType": "Bearer",
    "expiresAt": "2026-12-30T12:00:00Z",
    "role": "admin",
    "user": { "id": 1, "name": "System Admin", "email": "admin@erecharge.in", "roleId": 1, "isActive": true, "createdAt": "..." }
  }
}
```

Errors: `400` missing/invalid fields; `401` wrong email/password or inactive user.

#### `POST /api/User/AddAgent` — Admin only
Creates an Agent account (`RoleId = 2` always).

```json
{ "name": "Ravi Kumar", "email": "agent1@erecharge.in", "password": "Agent@123" }
```

Success `201` with `UserResponse`. Errors: `400` validation, `401`, `403` wrong role, `409` duplicate email.

#### `POST /api/User/AddUser` — Anonymous (bootstrap/backward compatibility)
Creates Admin or Agent from `roleId` (`1 = Admin`, `2 = Agent`).

```json
{ "name": "System Admin", "email": "admin@erecharge.in", "password": "Admin@123", "roleId": 1 }
```

> Kept anonymous so a fresh database can create its first Admin and existing behavior keeps working. In production it should be disabled/restricted after setup.

---

### 9.2 Customer APIs (`/api/Customer`)

All actions are under class-level `[Authorize]`; `Login` overrides with `[AllowAnonymous]`.

#### `POST /api/Customer/Login` — Anonymous
```json
{ "mobileNumber": "9876543210", "meterNumber": "MTR-1001" }
```

Success `200`:

```json
{
  "message": "Customer login successful.",
  "error": null,
  "code": 200,
  "data": {
    "accessToken": "eyJhbGciOi...",
    "tokenType": "Bearer",
    "expiresAt": "2026-12-30T12:00:00Z",
    "role": "customer",
    "customer": {
      "id": 1,
      "name": "Asha Sharma",
      "mobileNumber": "9876543210",
      "address": "12 MG Road, Pune",
      "meterNumber": "MTR-1001",
      "agentId": 2,
      "isActive": true,
      "createdAt": "..."
    }
  }
}
```

Errors: `400` missing fields; `401` invalid mobile/meter or inactive customer.

#### `POST /api/Customer/RegisterCustomer` — Admin or Agent
```json
{
  "name": "Asha Sharma",
  "mobileNumber": "9876543210",
  "address": "12 MG Road, Pune",
  "meterNumber": "MTR-1001",
  "agentId": 2
}
```

- Admin: `agentId` required; must be an existing active Agent.
- Agent: `agentId` in body is ignored; token user id is used.
- Success `201` with `CustomerResponse`.
- Errors: `400` invalid/missing fields or non-agent/inactive agent; `404` agent/customer not found; `409` duplicate meter number; `401`/`403` auth/ownership.

#### `PUT /api/Customer/UpdateCustomer/{id}` — Admin or Agent
Same body as register.

- Agent: only own customer (`403` otherwise); `agentId` stays token user id.
- Admin: any customer; can change `agentId` to reassign.
- Success `200` with updated `CustomerResponse`.
- Errors: `404` customer/agent missing; `409` meter number belongs to another customer; `400` validation; `403` ownership.

#### `GET /api/Customer/GetAllCustomer` — Admin only
Success `200` with array of `CustomerResponse`. Agent → `403`, no token → `401`.

#### `GET /api/Customer/GetCustomerById/{id}` — Admin or Agent
Admin: any customer. Agent: own customer only (`403` otherwise). Missing → `404`. Success `200` with `CustomerResponse`.

#### `GET /api/Customer/GetCustomerAgentBy` — Agent only
Returns only the logged-in Agent's customers (agent id from JWT). Success `200` with array. Admin → `403`.

---

### 9.3 Recharge/Wallet APIs (`/api/Recharge`)

#### `POST /api/Recharge/OnlineTopUp` — Customer only
Simulated successful online payment; credits the logged-in customer's wallet.

Request:
```json
{ "amount": 500, "paymentReference": "PAY-001" }
```

Success `201`:
```json
{
  "message": "Online top-up successful.",
  "error": null,
  "code": 201,
  "data": {
    "transactionId": 1,
    "customerId": 1,
    "meterNumber": "MTR-1001",
    "type": "TopUp",
    "source": "Online",
    "amount": 500,
    "referenceNumber": "PAY-001",
    "balance": 500,
    "balanceStatus": "Normal",
    "description": "Online payment top-up",
    "createdAt": "..."
  }
}
```

Rules/errors:
- Customer ID comes from token; sending `customerId` in body has no effect.
- `amount <= 0` → `400`; empty `paymentReference` → `400`.
- Duplicate `paymentReference` → `409`.
- Missing/invalid token → `401`; Admin/Agent token → `403`.

#### `POST /api/Recharge/CashTopUp` — Agent or Admin
```json
{ "customerId": 1, "amount": 100 }
```

- Agent: only own customer; other Agent's customer → `403`.
- Admin: any customer.
- Customer token → `403`; missing token → `401`.
- Success `201` with `TopUpResponse` (`type = TopUp`, `source = Cash`, generated `CASH-...` reference).
- `customerId <= 0` / `amount <= 0` → `400`; missing customer → `404`.

#### `POST /api/Recharge/MeterReading` — Anonymous (simulated meter)
```json
{ "meterNumber": "MTR-1001", "reading": 1250 }
```

Success `201`:
```json
{
  "message": "Meter reading recorded and customer charged.",
  "error": null,
  "code": 201,
  "data": {
    "readingId": 2,
    "customerId": 1,
    "meterNumber": "MTR-1001",
    "isInitialReading": false,
    "previousReading": 1100,
    "currentReading": 1250,
    "unitsConsumed": 150,
    "monthlyUnits": 250,
    "amountCharged": 600,
    "balance": 400,
    "balanceStatus": "Normal",
    "readingDate": "..."
  }
}
```

Rules/errors:
- Meter number trimmed/upper-cased; must exist (`404`).
- Reading negative → `400`; lower than previous reading → `400`.
- First reading returns `isInitialReading = true`, `previousReading = null`, `unitsConsumed = 0`, `amountCharged = 0`, and message `"Meter reading recorded."`.
- Charge is deducted from wallet; `balanceStatus` reflects low-balance flags.

#### `GET /api/Recharge/BalanceAndStatement` — Admin or Agent
Query parameters:

| Parameter | Required | Description |
|---|---|---|
| `customerId` | Yes | Customer id (`> 0`) |
| `fromDate` | No | Inclusive start date (`yyyy-MM-dd`) |
| `toDate` | No | Inclusive end date (`yyyy-MM-dd`) |

Example:
```
GET /api/Recharge/BalanceAndStatement?customerId=1&fromDate=2026-12-01&toDate=2026-12-31
```

Success `200`:
```json
{
  "message": "Balance and statement fetched successfully.",
  "error": null,
  "code": 200,
  "data": {
    "customerId": 1,
    "meterNumber": "MTR-1001",
    "balance": 400,
    "balanceStatus": "Normal",
    "fromDate": "2026-12-01T00:00:00",
    "toDate": "2026-12-31T00:00:00",
    "statement": [
      {
        "id": 1,
        "type": "TopUp",
        "source": "Online",
        "amount": 500,
        "unitsConsumed": null,
        "referenceNumber": "PAY-001",
        "description": "Online payment top-up",
        "createdAt": "..."
      },
      {
        "id": 2,
        "type": "Charge",
        "source": "MeterReading",
        "amount": 600,
        "unitsConsumed": 150,
        "referenceNumber": "MTR-...",
        "description": "Meter reading charge for 150 kWh",
        "createdAt": "..."
      }
    ]
  }
}
```

Rules/errors:
- `customerId <= 0` → `400`; `fromDate > toDate` → `400`.
- Missing customer → `404`; Agent viewing other Agent's customer → `403`.
- Statement amounts are positive; `type` distinguishes top-up vs charge.
- Balance is current overall wallet balance regardless of date range.

---

---

## 10. Step-by-step test flow (fresh database)

Create the database schema with migrations first, then start the API:

```bash
dotnet ef database update --project E-Recharge
dotnet run --project E-Recharge --launch-profile http
```

Swagger UI: `http://localhost:5137/swagger`. Copy tokens from login responses into the `Authorization: Bearer <token>` header.

1. **Create Admin (bootstrap)**
   `POST /api/User/AddUser` with `roleId: 1`.
2. **Admin login**
   `POST /api/User/Login` → copy `data.accessToken` as Admin token.
3. **Create Agents**
   `POST /api/User/AddAgent` twice with Admin token (e.g. Agent 1 id `2`, Agent 2 id `3`).
4. **Agent logins**
   `POST /api/User/Login` for both Agents → copy Agent tokens.
5. **Register customers**
   - Admin: `POST /api/Customer/RegisterCustomer` with Admin token and `agentId: 2`.
   - Agent 1: same endpoint with Agent 1 token and no `agentId` (body value ignored if sent).
6. **Test ownership**
   - `GET /api/Customer/GetCustomerAgentBy` with Agent 1 token → own customers only.
   - `GET /api/Customer/GetAllCustomer` with Agent token → `403`; Admin → all.
   - Agent 2 updating Agent 1's customer → `403`.
7. **Customer login**
   `POST /api/Customer/Login` with the customer's mobile + meter number → copy customer token.
8. **Online top-up**
   `POST /api/Recharge/OnlineTopUp` with customer token:
   ```json
   { "amount": 2000, "paymentReference": "PAY-001" }
   ```
   Repeating the same reference returns `409`.
9. **Cash top-up**
   - Agent 1 token: `POST /api/Recharge/CashTopUp` `{ "customerId": 1, "amount": 100 }` → `201`.
   - Agent 2 token for Agent 1's customer → `403`.
   - Admin token for any customer → `201`.
10. **Meter readings**
    - `POST /api/Recharge/MeterReading` `{ "meterNumber": "MTR-1001", "reading": 1000 }` → baseline, 0 charge.
    - `{ "meterNumber": "MTR-1001", "reading": 1100 }` → 100 units × ₹3 = ₹300.
    - `{ "meterNumber": "MTR-1001", "reading": 1300 }` → 100 units × ₹3 + 100 × ₹5 = ₹1000.
    - `{ "meterNumber": "MTR-1001", "reading": 1450 }` → 150 units × ₹7 = ₹1050.
11. **Balance/statement**
    - `GET /api/Recharge/BalanceAndStatement?customerId=1` with Admin or owning Agent token.
    - Add `fromDate`/`toDate` to filter inclusively.
    - Agent 2 → `403`; no token → `401`.

---

## 11. Database verification SQL

```sql
SELECT Id, Name, Email, RoleId, IsActive FROM dbo.Users;
SELECT Id, Name, MobileNumber, MeterNumber, AgentId, IsActive FROM dbo.Customers;
SELECT * FROM dbo.MeterReadings ORDER BY Id;
SELECT * FROM dbo.WalletTransactions ORDER BY Id;
SELECT Id, Name FROM dbo.Roles;
SELECT MigrationId, ProductVersion FROM dbo.__EFMigrationsHistory ORDER BY MigrationId;
```

Wallet balance for a customer:

```sql
SELECT ISNULL(SUM(Amount), 0) AS Balance
FROM dbo.WalletTransactions
WHERE CustomerId = 1;
```

---

## 12. Verification and tests performed

- `dotnet build E-Recharge.slnx --no-restore` → **0 warnings, 0 errors**.
- Role/ownership live tests on throwaway DB (`ERechargeRoleTestDb`): **32 passed**.
- Helper-refactor live tests on throwaway DB (`ERechargeHelperTestDb`): **21 passed**.
- Recharge/wallet live tests on throwaway DB (`ERechargeRechargeTestDb`): **57 passed**, covering online/cash top-ups, duplicate payment reference, ownership, initial baseline reading, all tariff tiers, calendar-month reset, warning/disconnection thresholds, and date-range statements.
- Customer-login/top-up access tests on throwaway DB (`ERechargeCustLoginTestDb`): **26 passed**, covering customer login success/failure/validation, Customer-only online top-up (including ignored body `customerId`), Agent/Admin cash top-up and ownership, Customer token rejection for cash top-up, anonymous `401`, and balance/statement access.
- Migrations-only + Dapper end-to-end test on a fresh throwaway DB (`ERechargeMigrationsOnlyTestDb`): **27 passed**, verifying `dotnet ef database update` creates all five app tables and records both migrations (no `Bills` table), and covering Admin/Agent/Customer login, customer register/read/update/ownership, Agent/Admin cash top-up and Customer online top-up, duplicate payment reference `409`, meter reading baseline and tiered charges, Warning/Disconnection/Normal flags, date-range statements, persistence of readings/wallet rows, removal of `GET /api/Bill/GetAllBills` (`404`), and Dapper persistence under a fresh migrated schema.
- Existing database `ERechargeCustomerDb`: migration `AddTrnactiontables` applied after seeding baseline migration history; existing `Users`, `Customers`, and `Roles` data preserved. The legacy `dbo.Bills` table and its history row remain from the earlier Bills module and can be dropped manually if desired. No test data left behind.
- Test databases were dropped and API processes stopped after each test run.
- No commits or pushes were made without permission.

---

## 13. Design notes and current limitations

1. **Online top-up authentication changed by requirement.** The original feature brief described a payment gateway callback; the later instruction required OnlineTopUp to work only with a Customer login token. Current implementation uses the Customer token and does not accept `customerId` from the body. If a real payment gateway must call server-to-server without a customer token, add a separate gateway callback endpoint (ideally with signature verification) rather than loosening this customer endpoint.
2. **Cash top-up is allowed for both Agent and Admin** per the later instruction. Agents remain restricted to their own customers; Admin can top up any customer.
3. **Customer login is passwordless** (mobile number + meter number) as requested. Anyone who knows both values can log in as that customer; if stronger security is needed later, add a password/OTP step.
4. **Customer balance/statement access** is currently restricted to Admin/Agent. Customers can only call OnlineTopUp; they cannot call BalanceAndStatement. If customers should see their own balance/statement, extend `[Authorize(Roles = "admin,agent")]` handling for role `customer` with self-ownership check.
5. **First meter reading is only a baseline**; charging starts from the second reading. This avoids charging for historical consumption before the system started tracking.
6. **Calendar-month tariff reset** uses the month of each reading's `ReadingDate`. If a single reading interval spans a month boundary, all units from that interval are applied in the month of the new reading.
7. **`AddUser` remains anonymous** for initial Admin setup/backward compatibility; secure or disable it in production after bootstrapping.
8. **No refresh token/logout/password reset** is implemented; issued JWTs expire after `Jwt:ExpiryMinutes` (60 minutes by default).

---

## 14. Viva / quick revision questions

1. **What does this project do?** It is an ASP.NET Core 8 Web API for prepaid electricity recharge: Admin/Agent/Customer login, customer ownership management, online/cash wallet top-ups, meter readings with monthly slab tariff charging, and balance/status/statement.
2. **Which APIs use the service layer and which call repository directly?** POST/PUT APIs go Controller → Service → Repository; GET APIs go Controller → Repository directly.
3. **How is the current wallet balance calculated?** Sum of signed `WalletTransactions.Amount` for the customer (top-ups positive, meter charges negative).
4. **How are low-balance flags defined?** `< 50` and `> 0` → `Warning`; `<= 0` → `Disconnection`; otherwise `Normal`.
5. **How is the tariff applied?** Per calendar month: first 100 units at ₹3, 101–300 at ₹5, above 300 at ₹7. For each reading, the marginal charge is `tieredCharge(month + consumed) − tieredCharge(month)`.
6. **Why do agents need a token-derived id?** So an Agent can only create/update/view their own customers; body `agentId` is ignored, and other customers return `403`.
7. **How are JWT roles checked?** Login writes lowercase `role` (`admin`/`agent`/`customer`); `[Authorize(Roles = "...")]` checks that claim.
8. **What are the JWT claims?** Admin/Agent: `sub`, `email`, `unique_name`, `jti`, `role`. Customer: `sub`, `unique_name`, `jti`, `role=customer`, `mobile_number`, `meter_number`.
9. **How are passwords stored?** PBKDF2-SHA256 with random salt and 100,000 iterations (`PasswordHasher`); only the hash is stored.
10. **How are duplicate payments prevented?** `WalletTransactions.ReferenceNumber` has a unique index; the service checks for an existing reference and returns `409` before inserting.
11. **How is a meter reading and its charge kept consistent?** `RechargeRepository.AddReadingAsync` opens a Dapper transaction, inserts the `MeterReading` and optional charge `WalletTransaction`, then commits once, so both commit or roll back together.
12. **How is a new/existing database created or updated?** Only through EF Core migrations: run `dotnet ef database update --project E-Recharge`. The two migrations create `Roles`/`Users`/`Customers` and `MeterReadings`/`WalletTransactions`; startup does not create or patch tables.
13. **What is a DTO vs an entity?** Entities (`Customer`, `User`, `Role`, `MeterReading`, `WalletTransaction`) map to tables. DTOs (`*Request`, `*Response`, `ApiResponse`) define the HTTP contract and never create tables.
14. **How do all errors keep the same JSON shape?** `ExceptionHandlingMiddleware` converts custom exceptions to `ApiResponse.Fail`; `InvalidModelStateResponseFactory` handles validation errors; `UseStatusCodePages` wraps framework 401/403/404/405/415 responses.
15. **Which database library do repositories use?** Dapper with `Microsoft.Data.SqlClient` (`IDbConnection` injected into each repository). EF Core 8 remains only for `dotnet ef database update` migrations via `AppDbContext`.
