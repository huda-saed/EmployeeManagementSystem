# EMS Cloud - Cloud-Based Employee Management System

ASP.NET Core MVC (.NET 10) - EF Core - SQL Server / Azure SQL - ASP.NET Core Identity - Bootstrap 5.

## Features
- **Auth**: login/logout, `Admin` and `Employee` roles, hashed passwords (Identity), lockout after 5 failures, every page requires login by default.
- **Admin**: dashboard with charts, employees (CRUD, search/filter, photo upload, auto IDs `EMP0001`...), departments (CRUD, assign employees, stats), attendance (daily recording, late rule, history), payroll (generate monthly, allowances/deductions, net salary), leave approval + leave types, reports with **PDF and Excel export**.
- **Employee portal**: personal info, attendance with check-in/out, salary records, leave requests and balances, profile + password update.
- Profile pictures are stored in the database (works on Azure App Service where the file system is not persistent).

## Run locally (Visual Studio 2026 / .NET 10 SDK)
1. Open `EmployeeManagementSystem.sln`.
2. Local DB: `appsettings.Development.json` uses SQL Server LocalDB (installed with Visual Studio's "ASP.NET and web development" workload). Change the connection string if you use another SQL Server.
3. Press **F5**. The database is created and seeded automatically on first start.

Demo accounts (development only, from `appsettings.Development.json`):

| Role | Email | Password |
|------|-------|----------|
| Admin | admin@company.com | Admin@12345 |
| Employee | sarah.johnson@company.com (any seeded employee, `first.last@company.com`) | Employee@12345 |

### Optional: EF Core migrations
The app calls `EnsureCreated()` when no migrations exist, otherwise `Migrate()`. To use migrations:
```
dotnet tool install --global dotnet-ef
dotnet ef migrations add InitialCreate
```
Drop the existing database first if it was created before the migration was added (`dotnet ef database drop`).

## Configuration (no secrets in code)
| Setting | Purpose |
|---|---|
| `ConnectionStrings:DefaultConnection` | SQL Server / Azure SQL connection string |
| `Seed:AdminEmail`, `Seed:AdminPassword` | Admin account created at first start (skipped if password empty) |
| `Seed:EmployeePassword` | If set, the 12 sample employees get login accounts with this password |

On Azure these are set as App Service settings (`Seed__AdminPassword`, etc.); locally use `dotnet user-secrets` or `appsettings.Development.json`. `appsettings.json` contains no passwords.

## Deploy to Azure (public URL for your instructor)
Requires an Azure subscription (Azure for Students works). Replace `<unique>` with something unique.

```bash
az login
az group create -n ems-rg -l westeurope

# Azure SQL
az sql server create -g ems-rg -n ems-sql-<unique> -l westeurope -u emsadmin -p "<StrongSqlPassword1!>"
az sql server firewall-rule create -g ems-rg -s ems-sql-<unique> -n AllowAzureServices --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0
az sql db create -g ems-rg -s ems-sql-<unique> -n EmployeeManagementDb --service-objective Basic

# App Service
az appservice plan create -g ems-rg -n ems-plan --sku B1
az webapp list-runtimes            # pick the .NET 10 runtime string shown here
az webapp create -g ems-rg -p ems-plan -n ems-app-<unique> --runtime "<.NET 10 runtime from list>"

# Secure configuration
az webapp config connection-string set -g ems-rg -n ems-app-<unique> -t SQLAzure --settings \
  DefaultConnection="Server=tcp:ems-sql-<unique>.database.windows.net,1433;Initial Catalog=EmployeeManagementDb;User ID=emsadmin;Password=<StrongSqlPassword1!>;Encrypt=True;TrustServerCertificate=False;Connection Timeout=30;"
az webapp config appsettings set -g ems-rg -n ems-app-<unique> --settings \
  ASPNETCORE_ENVIRONMENT=Production Seed__AdminEmail=admin@company.com Seed__AdminPassword="<AdminPassword1>" Seed__EmployeePassword="<EmployeePassword1>"

# Publish
dotnet publish -c Release -o publish
cd publish && zip -r ../publish.zip . && cd ..
az webapp deploy -g ems-rg -n ems-app-<unique> --src-path publish.zip --type zip
```
Site: `https://ems-app-<unique>.azurewebsites.net` - log in as the admin you configured. Give your instructor the URL and an account.

**Alternative (Visual Studio):** right-click the project > Publish > Azure > Azure App Service, create the App Service and Azure SQL Database from the wizard, then add the settings above in the Azure portal (Settings > Environment variables).

### Tips
- First request after deployment creates and seeds the database (can take ~30 s).
- If the app shows a 500 error, check Azure portal > Log stream; the usual cause is a wrong connection string or SQL firewall.
- Use at least a Basic tier for Azure SQL and B1 for App Service for reliable demos.
- Change the seeded demo passwords before sharing the site publicly.

## Project structure
`Controllers/` MVC controllers - `Models/` entities and view models - `Data/` DbContext and seeder - `Services/` report builder (PDF via QuestPDF Community license, Excel via ClosedXML), attendance rules - `Views/` Razor views - `wwwroot/` CSS/JS.
