# DECISIONS

This file records the requirements that were unclear or risky while building the E-Recharge API, what was decided, and why. `GUIDE.md` explains the final APIs, rules, and architecture in detail.

## 1. Admin and Agent accounts share one `Users` table

**Situation.** Admin and Agent both log in with email and password, but only Agents own customers.

**Decision.** Keep one `Users` table with `RoleId` referencing `Roles` (`1 = Admin`, `2 = Agent`, seeded by migration). Admin-only endpoints use `[Authorize(Roles = "admin")]`; Agent endpoints use `[Authorize(Roles = "agent")]`. Login writes a lowercase `role` claim (`"admin"` / `"agent"`) because `[Authorize(Roles = ...)]` matching is case-sensitive.

**Trade-off.** Simple and matches the existing authentication model; a separate Agents table would duplicate login data and complicate joins.

## 2. `AddUser` stays anonymous; `AddAgent` is Admin-only

**Situation.** Admin must be able to add Agents with login credentials, but the existing `AddUser` endpoint was anonymous and needed so a fresh database can create its first Admin. Removing or restricting `AddUser` could break existing clients or lock out setup.

**Decision.** Keep `POST /api/User/AddUser` anonymous with `roleId` for bootstrap/backward compatibility. Add `POST /api/User/AddAgent` with `[Authorize(Roles = "admin")]`; it never accepts `roleId` and always creates an Agent (`RoleId = 2`). Both share the same service validation, password hashing, and duplicate-email handling.

**Trade-off.** `AddUser` can still create an Admin if exposed publicly; it should be restricted or disabled after initial setup in a real deployment.

## 3. Agent ownership: token-derived id, `403` for other agents

**Situation.** Requirements say each customer belongs to one Agent, an Agent manages only their own customers, Admin assigns customers to agents, and the agent id must not be trusted from the body when an Agent registers a customer.

**Decision.**
- For Admin register/update, `agentId` is required and must point to an existing active user with `RoleId = 2`.
- For Agent register/update, `agentId` is always the logged-in user id from the JWT; any body value is ignored.
- `GetAllCustomer` is Admin-only; `GetCustomerAgentBy` is Agent-only and reads the agent id from the token; `GetCustomerById` and `UpdateCustomer` allow Admin any customer and Agent own customers only.
- Missing customer/agent → `404`; existing customer owned by another Agent → `403 Forbidden` with a clear message.
- `CurrentUserHelper` (scoped, backed by `IHttpContextAccessor`) centralizes reading the logged-in id and admin role for controllers and services.

**Trade-off.** Returning `403` reveals that a customer id exists to an authenticated Agent, but it is clearer than disguising an ownership failure as `404`. Ignoring a body `agentId` sent by an Agent is forgiving for clients that reuse a shared request DTO.

## 4. GET APIs call repositories directly; POST/PUT use services

**Situation.** The architecture requires `Controller → Repository` for GET and `Controller → Service → Repository` for POST/PUT, while ownership rules still need to be enforced on GET.

**Decision.** `CustomerController` injects `ICustomerService` for writes and `ICustomerRepository` for reads; `RechargeController` injects `IRechargeService` for POST top-ups/readings and `IRechargeRepository` for `BalanceAndStatement`. GET ownership checks are simple checks in the controller using `CurrentUserHelper`; write-side business rules stay in services.

**Trade-off.** A small authorization check lives in the controller for GET-by-id and balance/statement, while the required layer flow is preserved.

## 5. Bills module removed — not in final requirements

**Situation.** An earlier role-based prompt mentioned "View All Bills" for Admin, so a read-only Bills module (`Bill` entity, `BillResponse`, `IBillRepository`/`BillRepository`, `BillController`, `GET /api/Bill/GetAllBills`, and the `AddBillsTable` migration) was added. The final consolidated requirements list (customers/agents, top-ups, meter readings, tariff, balance/statement, low balance, login) does not mention bills at all.

**Decision.** Remove all Bills code: controller, DTO, entity, repository interface and implementation, DI registration, `AppDbContext` DbSet/mapping, `AddBillsTable` migration and its designer, the Bill blocks from the EF model snapshot and `AddTrnactiontables` designer, and the Bills request from `E-Recharge.http`. The final schema has five app tables: `Roles`, `Users`, `Customers`, `MeterReadings`, `WalletTransactions`.

**Trade-off.** The API is limited to the stated requirements. An older database may still have the leftover `dbo.Bills` table and `AddBillsTable` row in `__EFMigrationsHistory`; they are harmless to the code and can be dropped manually. New databases created from the current migrations will not include `Bills`.

## 6. Wallet is a ledger of signed transactions

**Situation.** The wallet needs top-ups, meter charges, current balance, statement, and auditability.

**Decision.** Store every movement in `WalletTransactions`:
- top-ups have positive `Amount`, `Type = TopUp`, `Source = Online` or `Cash`;
- meter charges have negative `Amount`, `Type = Charge`, `Source = MeterReading`, and store `UnitsConsumed`;
- current balance is `SUM(Amount)` for the customer (null treated as `0`);
- `ReferenceNumber` is required and unique at the database level: online uses the payment reference, cash uses `CASH-<guid>`, meter charge uses `MTR-<guid>`.

**Trade-off.** No separate balance column means the ledger is the single source of truth and cannot drift from transaction history; balance requires a small aggregate query, which is fine at this scale.

## 7. Online top-up requires Customer login (per later instruction)

**Situation.** The original feature brief described the payment gateway calling the API when payment succeeds and simulating the gateway with an endpoint. Later the user requested a Customer login API and said OnlineTopUp can be done only with a Customer login token.

**Decision.** `POST /api/Recharge/OnlineTopUp` has `[Authorize(Roles = "customer")]`. The request body contains only `amount` and `paymentReference`; the customer id comes from the JWT `sub` claim, so a customer always tops up their own wallet. A body `customerId` is ignored. Duplicate `paymentReference` returns `409` and does not double-credit.

**Trade-off.** This matches the latest instruction and removes trust in a client-supplied customer id, but it is not a real server-to-server gateway callback. If a real payment gateway must call the API without a customer token, a separate callback endpoint with gateway signature verification should be added rather than making this endpoint anonymous again.

## 8. Cash top-up: Agent own customers, Admin any customer

**Situation.** The original brief said an Agent tops up a customer's wallet. Later the user requested `CashTopUp` be callable by Agent and Admin.

**Decision.** `POST /api/Recharge/CashTopUp` is `[Authorize(Roles = "agent,admin")]`. Agent: customer must exist and belong to the logged-in Agent (`403` otherwise). Admin: any existing customer. Customer token → `403`; anonymous → `401`. Description records whether an admin or agent performed it.

**Trade-off.** Admin has broad cash-top-up ability as requested; auditability relies on the generated transaction description/reference.

## 9. Customer login uses mobile number + meter number

**Situation.** Customers were added only as records owned by Agents; they had no way to log in, but OnlineTopUp now needs a Customer token. No customer password/OTP fields exist.

**Decision.** Add `POST /api/Customer/Login` (anonymous) accepting `mobileNumber` and `meterNumber`. It requires an existing active customer; returns a JWT with `role = "customer"`, `sub = Customers.Id`, name, mobile number, and meter number claims, plus customer details. Invalid credentials or inactive customer → `401`.

**Trade-off.** It avoids changing the `Customers` table or adding passwords/OTP, but anyone who knows both values can log in as that customer. If stronger customer security is needed, add a password or OTP flow later.

## 10. Meter readings: baseline, decreasing readings, and monthly tariff

**Situation.** Meters report cumulative kWh; the system must charge units since the last reading with a monthly slab tariff. Edge cases: first reading, lower reading, and charges spanning slab boundaries/month boundaries.

**Decision.**
- `POST /api/Recharge/MeterReading` is anonymous (simulated meter) with `meterNumber` and `reading`.
- Meter number trimmed/upper-cased; unknown meter → `404`; negative reading → `400`.
- First reading is stored with `PreviousReading = null`, `UnitsConsumed = 0`, `AmountCharged = 0`, and creates no wallet transaction.
- Later readings: reject `reading < latest.CurrentReading` with `400`; `unitsConsumed = current - previous`.
- Monthly usage is the sum of `UnitsConsumed` in `MeterReadings` for the current calendar month (`ReadingDate >= monthStart && < nextMonthStart`).
- Charge is marginal across slabs: `tiered(monthlyBefore + consumed) - tiered(monthlyBefore)`, rounded to 2 decimals; slabs are 0–100 at ₹3, 100–300 at ₹5, above 300 at ₹7.
- `RechargeRepository.AddReadingAsync` inserts the reading and optional charge transaction inside one database transaction so both commit together.

**Trade-off.** Tiers reset per calendar month even if one reading interval crosses a month boundary; all units from that interval are priced in the month of the new reading. This keeps the rule simple and deterministic without splitting a single reading across months.

## 11. Balance, statement, and low-balance flags

**Situation.** Need current balance, statement for any date range, and warning/disconnection flags.

**Decision.**
- `GET /api/Recharge/BalanceAndStatement` requires `customerId > 0`; `fromDate`/`toDate` optional and inclusive by day; `fromDate > toDate` → `400`.
- Admin can query any customer; Agent only own customers (`403`); missing customer → `404`.
- `Statement` entries show positive `Amount` with `Type` (`TopUp`/`Charge`) and `Source`; ordered by `CreatedAt`, then `Id`.
- Current balance is the full ledger balance regardless of the statement date range.
- `WalletHelper.GetBalanceStatus`: `balance <= 0` → `Disconnection`; `balance < 50` → `Warning`; otherwise `Normal`. The same status is returned on top-up, meter-reading, and balance/statement responses.

**Trade-off.** Statement responses show magnitudes rather than signed amounts because `Type` already identifies direction; a client computing sign must check `Type`. The date-filtered statement is transaction-level, not a running-balance statement as of `toDate`.

## 12. Schema changes only through EF Core migrations (no DatabaseInitializer)

**Situation.** Initially `DatabaseInitializer.EnsureSchema` was added to run `EnsureCreated()` and patch missing tables for an existing database, and migrations were also added. The existing database had an empty `__EFMigrationsHistory`, causing `Update-Database` to try recreating `Roles`. The user later clarified that no `DatabaseInitializer` is needed because the project schema should be created only by running migrations.

**Decision.**
- Remove `DatabaseInitializer.cs` and its startup call from `Program.cs`.
- Use EF Core migrations as the only schema mechanism: `AddUserCustomerAndRoleTables` and `AddTrnactiontables` (the Bills migration was later removed with the Bills module). `AppDbContext` is retained only for `dotnet ef database update`; repositories use Dapper (decision 14).
- To fix the existing `ERechargeCustomerDb`, insert baseline history rows for the existing migrations (whose tables already existed), then run `dotnet ef database update --project E-Recharge --no-build` so only `AddTrnactiontables` runs and creates `MeterReadings` and `WalletTransactions`. Existing data was preserved.
- Verify a fresh database end-to-end by running `dotnet ef database update` only (no startup schema code).

**Trade-off.** Running the API on a brand-new database now requires running `dotnet ef database update` first; the app no longer creates tables automatically at startup. This is explicit and keeps schema history consistent with the migrations.

## 13. Verification without touching existing data

**Situation.** The existing `ERechargeCustomerDb` contains real users/customers (including user `pooja` with unknown password) and could not be used for destructive or role-matrix tests.

**Decision.** Run live tests against throwaway databases by overriding `ConnectionStrings__DefaultConnection` per run, then drop the test database and stop the API. Use the existing database only for the migration fix and schema/data-preservation check.

**Outcome (final state).**
- Release build (`dotnet build E-Recharge.slnx -c Release`): 0 warnings, 0 errors.
- Role/ownership tests (`ERechargeRoleTestDb`, before Dapper switch): 32 passed.
- `CurrentUserHelper` refactor tests (`ERechargeHelperTestDb`, before Dapper switch): 21 passed.
- Recharge/wallet tests (`ERechargeRechargeTestDb`, before Dapper switch): 57 passed (top-ups, duplicate reference, ownership, baseline, all tariff tiers, month reset, warning/disconnection, date-range statement).
- Customer-login/access tests (`ERechargeCustLoginTestDb`, before Dapper switch): 26 passed.
- Migrations-only + Dapper fresh DB test (`ERechargeMigrationsOnlyTestDb`, after Bills removal and Dapper switch): **27 passed** (2 migrations applied, 5 tables created with no `Bills`; Admin/Agent/Customer login, customer register/read/update/ownership, Agent/Admin cash top-up and Customer online top-up, duplicate reference `409`, meter baseline and slab charges, Warning/Disconnection/Normal flags, date-range statement, Dapper persistence counts, `GET /api/Bill/GetAllBills` → `404`).
- Existing `ERechargeCustomerDb` still has existing `Users`/`Customers`/`Roles` rows preserved; its legacy `dbo.Bills` table and `AddBillsTable` history row remain from the earlier module and can be dropped manually.

## 14. Repository database operations use Dapper (EF Core only for migrations)

**Situation.** The initial role-based prompt said to use SQL Server and Entity Framework Core, and the repositories were implemented with `AppDbContext`. A later instruction asked: “in repostory side use dapper for database opration”. The schema still has to be created only through EF Core migrations (decision 12).

**Decision.**
- Add `Dapper` 2.1.89 (using the `Microsoft.Data.SqlClient` provider already referenced by the EF SQL Server package).
- Register a scoped `IDbConnection` as `SqlConnection` built from `ConnectionStrings:DefaultConnection` in `Program.cs`.
- Rewrite `CustomerRepository`, `UserRepository` and `RechargeRepository` to inject `IDbConnection` and run explicit parameterized SQL with Dapper (`QueryAsync`, `QueryFirstOrDefaultAsync`, `ExecuteAsync`, `ExecuteScalarAsync`). No repository references `AppDbContext` or EF Core anymore.
- Use `DynamicParameters` with `DbType.DateTime2` for `datetime2` columns so inserts and range filters keep full precision.
- Use a Dapper transaction in `RechargeRepository.AddReadingAsync` so the meter reading and its optional wallet charge commit/roll back together.
- Keep `AppDbContext` and the EF Core packages registered only so `dotnet ef database update` can build/apply migrations; it is not used at runtime by repositories.
- Replace the middleware's `DbUpdateException` catch with `SqlException` handling for SQL Server constraint numbers `2601`, `2627` (unique) and `547` (FK), returning the same `409 Conflict` envelope.

**Trade-off.** SQL strings and column lists are now explicit and must be kept in sync with the EF migration model manually. In exchange, repository database access is direct, parameterized Dapper calls, while migrations remain managed through EF Core as required.

## 15. Source control

No commits or pushes were made without explicit permission. All changes remain in the working tree for the repository owner to review and commit.
