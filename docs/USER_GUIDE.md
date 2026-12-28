# STAFFLY user guide

STAFFLY is a Windows WPF course project. Use synthetic data for assessment. Back up an existing database before applying an upgrade.

## Install and upgrade

1. Install SQL Server or SQL Server Express. SSMS alone is not the database engine.
2. Extract the Windows x64 release ZIP. Set `ConnectionStrings:DefaultConnection` in the supplied `appsettings.json` to your SQL Server and database. Alternatively, set `STAFFLY_CONNECTION_STRING` in the process environment. Never commit a real database password.
3. Run the release's `STAFFLY-migrations.sql` in SSMS against the intended database. The script is idempotent. For a source checkout, run `dotnet tool restore`, then `dotnet ef database update --project StafflyApp/StafflyApp`.
4. Start `StafflyApp.exe`. The release includes the .NET runtime; SQL Server is still required separately.

New demo databases have `admin / 123`, `manager / abc`, and `staff / a1b2`. All three passwords are stored as BCrypt hashes and must be changed before opening the main window. An upgrade preserves passwords that have already been changed. These public demo credentials are unsuitable for production data.

Five wrong passwords lock an account. Admin can unlock it in Accounts by activating the account, which clears the failure counter. A password reset produces a temporary password shown to Admin only; Admin must communicate it to the intended user. The login form never reveals or autofills it.

## System Admin

- **Accounts:** create Staff or Manager accounts, lock/unlock access, and reset passwords. New/reset accounts must change their password on sign-in.
- **Dept Limits:** enter a new department name, nonnegative limit and optional existing parent ID, then choose **ADD DEPARTMENT**. Existing names, parent IDs and limits can be edited in the grid. Press Enter to save a cell. A limit below the actual non-resigned headcount, a missing parent, a duplicate name or a hierarchy cycle is refused.
- **Audit Logs:** search by action or detail and refresh the list. **EXPORT PDF** exports the current filtered list to the chosen PDF file. The viewer is read-only; SQL Server also refuses normal UPDATE and DELETE statements on AuditLogs. Database owners can still change database objects, so this is not a guarantee against a database administrator.
- **Backup:** use **BACKUP DATABASE** in Dept Limits. The path is on the SQL Server computer, which may differ from the desktop client. SQL Server needs permission to write there. The operation creates a native `.bak` with checksum and does not erase existing backup sets.
- **Restore:** choose **RESTORE TO NEW DATABASE**, enter an existing server-side backup path, then a new database name. Existing databases cannot be overwritten. To use the restored database, close STAFFLY and update the connection setting.

## HR Staff

1. Open **Employees**, then **ADD EMPLOYEE**. Enter name, valid email, unique phone, date of birth, department and contract type. The employee must already be 18 on the save date. Allowed contracts are Full-time, Part-time and Probationary.
2. Search or filter the employee list. Open the eye icon to edit a profile. Changing status to **Resigned**, or choosing the resignation action, retains the employee and contracts and disables any linked user accounts. On-leave also retains the record. Department capacity counts all non-resigned employees.
3. Open **Payroll**, choose department, month and year, and download the template. The first sheet has Employee ID, Basic Salary, Bonuses and Deductions. Use numeric, nonnegative amounts; blank bonus/deduction means zero. Every employee must belong to the selected department. Correct all errors, including duplicate IDs, before submitting.
4. A submitted sheet is Pending. Read a Manager's rejection reason, correct the file and resubmit. Approved sheets cannot be re-imported.

## HR Manager

- **Dashboard:** choose the period to view approved payroll budgets and department distribution. Departments at capacity are highlighted. Resigned employees are excluded from the workforce count.
- **Employees:** open a profile, choose a different target department, then **Transfer**. A full target is refused. The department change, history row, counts and automatic database audit entries are committed together. Legacy profiles missing required data must first be corrected by HR Staff.
- **Departments:** import `.xlsx` attendance for the selected month/year. Columns are Employee ID, Employee Name, Date and Status. Date cells may be Excel dates, `dd/MM/yyyy` or ISO `yyyy-MM-dd`; Status must be `Late` or `Absent`.
- Review every attendance row before saving. Invalid periods, unknown/resigned employees, invalid statuses and duplicate employee/date pairs block the whole batch. A re-import replaces only matching employee/date pairs and preserves omitted employees/dates. Locked attendance cannot be replaced. Removing an entry from a later file does not delete the saved entry.
- **Payroll:** review the Pending sheet, then approve or reject with a reason. The final decision is checked against the current database status. Only Approved payroll contributes to the budget chart.

## Verification and limitations

`tests/AttendanceRegression` contains pure validation regression checks. `tests/SqlIntegration` uses an explicitly configured, new `StafflyTest*` database, exercises migrations, upgrades, rollback, permissions, payroll, attendance, backup/restore and WPF rendering, and writes evidence to `artifacts/sql-integration`. It refuses an existing database and never resets a non-test database.

Recorded rendering timings describe the test fixture and machine. They do not establish concurrency or production load performance. The legacy LiveCharts dependencies still generate compatibility warnings. Recruitment, leave requests, social insurance, ESS, Web API and biometric integration remain outside the delivered desktop scope.
