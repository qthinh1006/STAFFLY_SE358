# STAFFLY: A Human Resource Management System

STAFFLY is a desktop human resource management application built with **WPF on .NET 8** and **Microsoft SQL Server**, following the MVVM pattern. It covers employee records, departments and headcount limits, attendance import, payroll approval, an HR dashboard and audit logs.

Course project for SE358, Team 10.

## Technology stack

| Part | Technology |
|---|---|
| User interface | WPF (`net8.0-windows`), Material Design in XAML |
| Pattern | MVVM with CommunityToolkit.Mvvm |
| Database | Microsoft SQL Server |
| Data access | Entity Framework Core 8, Microsoft.Data.SqlClient |
| Excel import | EPPlus 8 (non-commercial license) |
| Charts | LiveCharts.Wpf |
| Password hashing | BCrypt.Net-Next |

## Features by role

### System Admin

- **Accounts:** create user accounts, assign roles, lock or unlock accounts and reset passwords.
- **Audit Logs:** view recorded actions and search them by action or detail.
- **Dept Limits:** set the headcount limit of each department.

### HR Manager

- **Dashboard:** active workforce, monthly payroll budget by department and headcount share.
- **Employees:** view employee profiles and transfer employees between departments. A transfer is blocked when the target department is full, and each transfer is written to the audit log.
- **Departments:** import monthly attendance from Excel and compare absences and late arrivals by department.
- **Payroll:** approve or reject the payroll sheets submitted by HR Staff.

### HR Staff

- **Employees:** add and update employee records, including contract type and department. A new employee cannot be added to a department that has reached its headcount limit.
- **Payroll:** download the Excel template, import a payroll sheet, review validation errors and submit it to the HR Manager.

## Scope of this version

STAFFLY is a desktop application that connects directly to SQL Server. Attendance data comes from Excel files.

This version does not include leave requests, recruitment, performance evaluation, social insurance, a Web API or biometric attendance devices.

## Project structure

```text
├── .github/workflows/        # CI build, dependency audit and release
├── SQLQuery1.sql             # Early design script, not needed for setup
├── SQLQuery2.sql             # Early design script, not needed for setup
└── StafflyApp/
    ├── StafflyApp.sln
    └── StafflyApp/
        ├── Assets/           # Logos and payslip HTML template
        ├── Business/         # Excel helper
        ├── Data/             # StafflyDbContext, connection settings, repositories
        ├── Documents/        # ERD and SQL design script
        ├── Helpers/          # Password hashing, user session, XAML converter
        ├── Migrations/       # EF Core migrations
        ├── Models/           # Entities and import models
        ├── Services/         # Employee, payroll and Excel services
        ├── ViewModels/
        ├── Views/
        ├── App.xaml
        └── appsettings.json  # Database connection string
```

## Setup

### Requirements

- Windows 10 or 11
- Visual Studio 2022 with the **.NET desktop development** workload, or the .NET 8 SDK
- Microsoft SQL Server (Express is enough)

### 1. Get the source

```bash
git clone https://github.com/qthinh1006/STAFFLY_SE358.git
```

Open `StafflyApp/StafflyApp.sln` in Visual Studio.

### 2. Set the connection string

Edit `StafflyApp/StafflyApp/appsettings.json`. The default value points to a local SQL Server Express instance and a database named `QLNS`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=.\\SQLEXPRESS;Database=QLNS;Trusted_Connection=True;TrustServerCertificate=True;"
  }
}
```

Change `Server` to match your instance, for example `Server=.` for a default instance.

### 3. Create the database

In Visual Studio, open **Tools > NuGet Package Manager > Package Manager Console** and run:

```powershell
Update-Database
```

The migrations create the `QLNS` database, five departments and three demo accounts. There is no sample employee data. Do not run the SQL scripts in the repository first, because their tables conflict with the migrations.

### 4. Run the application

Press **F5** in Visual Studio. To use the command line instead:

```bash
cd STAFFLY_SE358/StafflyApp/StafflyApp
dotnet run
```

If the build reports that a file is locked (MSB3027 or MSB3021), close the running application and rebuild.

## Demo accounts

| Role | Username | Password |
|---|---|---|
| System Admin | `admin` | `123` |
| HR Manager | `manager` | `abc` |
| HR Staff | `staff` | `a1b2` |

After an Admin reset, the Admin must give the temporary password to the user directly. The sign-in screen never reveals or fills it in.

New demo databases force a password change. Five failed attempts lock the account until Admin unlocks it.

These accounts are for local demos only. Do not use this version with real employee data.

## Excel file formats

Both imports read the first worksheet of the file.

**Attendance** (HR Manager, Departments): the first row is the header and the columns must be in this order.

| Column A | Column B | Column C | Column D |
|---|---|---|---|
| Employee ID | Employee Name | Date | Status (`Late` or `Absent`) |

Choose the target month and year before loading the file. All rows must refer to that period, have an active employee ID and status `Late` or `Absent`, and have no duplicate employee/date pair. Saving replaces only matching employee/date entries; other employees and dates are preserved. Re-importing a corrected file does not remove entries omitted from that file.

**Payroll** (HR Staff, Payroll): use the template downloaded from the Payroll screen. Its columns are `Employee ID`, `Basic Salary`, `Bonuses` and `Deductions`. A sheet must pass validation before it can be submitted.

## Contributing

1. Create a branch from the latest `main`, for example `feature/<name>` or `fix/<name>`.
2. Commit, push the branch and open a pull request into `main`.
3. Merge after the **Build WPF** and **Dependency Audit** checks pass.

Do not push directly to `main`.

## Release

Pushing a tag that starts with `v`, such as `v1.0`, runs `.github/workflows/release.yml`. The workflow publishes a self-contained Windows x64 build and attaches `STAFFLY-win-x64.zip` to a GitHub release. The database still has to be created with the steps above.

## Final handover

See [the role-based user and installation guide](docs/USER_GUIDE.md) for account lockout/reset, employee validation and resignation, department hierarchy, audit PDF export, native backup/restore, and test instructions. The closing migration upgrades unchanged demo passwords to BCrypt without resetting passwords users have already changed.

The release ZIP includes an idempotent `STAFFLY-migrations.sql` script. Apply it before starting this version against an existing database.
