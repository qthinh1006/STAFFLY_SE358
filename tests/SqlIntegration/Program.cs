using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Data.SqlClient;
using OfficeOpenXml;
using StafflyApp.Data;
using StafflyApp.Data.Repositories;
using StafflyApp.Helpers;
using StafflyApp.Models;
using StafflyApp.Services;
using StafflyApp.ViewModels;

internal static class Program
{
    static readonly List<object> Results = new();
    static string Output = "artifacts/sql-integration";
    static void Check(bool passed, string id, string description)
    {
        Results.Add(new { id, description, passed, utc = DateTime.UtcNow });
        Console.WriteLine($"{(passed ? "PASS" : "FAIL")}: {id} {description}");
        if (!passed) throw new Exception(id + ": " + description);
    }
    static void Refused(Action action, string id, string description)
    { bool refused = false; try { action(); } catch { refused = true; } Check(refused, id, description); }
    static void Sql(string text) { using var db = new StafflyDbContext(); db.Database.ExecuteSqlRaw(text); }
    static Employee Employee(string suffix, int department) => new() { FullName = "C25 Test " + suffix, Email = $"c25.{suffix}@example.test", Phone = "090" + suffix, Address = "Synthetic test data", DateOfBirth = DateTime.Today.AddYears(-30), DepartmentID = department, Status = "Active", ContractType = "Full-time", StartDate = DateTime.Today };
    static AttendanceImportModel Attendance(int id, int dept, int day, string status = "Late") => new() { EmployeeID = id, DepartmentID = dept, Date = new DateTime(2026,12,day), Status = status };
    static string PayrollFile(string name, params object[][] rows)
    {
        var path = Path.Combine(Output, name + ".xlsx"); using var package = new ExcelPackage(); var sheet = package.Workbook.Worksheets.Add("Payroll");
        string[] headers = { "Employee ID", "Basic Salary", "Bonuses", "Deductions" };
        for (int c=0;c<4;c++) sheet.Cells[1,c+1].Value=headers[c];
        for (int r=0;r<rows.Length;r++) for(int c=0;c<rows[r].Length;c++) sheet.Cells[r+2,c+1].Value=rows[r][c];
        package.SaveAs(new FileInfo(path)); return path;
    }
    [STAThread]
    static int Main(string[] args)
    {
        if(args.Length>0) Output=args[0]; Directory.CreateDirectory(Output);
        try { Run(); return 0; } catch(Exception ex) { Console.Error.WriteLine(ex); return 1; }
        finally { File.WriteAllText(Path.Combine(Output,"results.json"),JsonSerializer.Serialize(Results,new JsonSerializerOptions { WriteIndented=true })); }
    }
    static void Run()
    {
        if(string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("STAFFLY_CONNECTION_STRING"))) throw new Exception("Set STAFFLY_CONNECTION_STRING to a NEW disposable database.");
        var connection=new SqlConnectionStringBuilder(DatabaseConfig.ConnectionString);
        if(!connection.InitialCatalog.StartsWith("StafflyTest")) throw new Exception("Tests only use NEW StafflyTest* databases.");
        ExcelPackage.License.SetNonCommercialPersonal("STAFFLY academic testing"); UserSession.Instance.UserID=1; UserSession.Instance.RoleID=1;
        using(var db=new StafflyDbContext())
        {
            if(db.Database.CanConnect()) throw new Exception("Use a NEW test database. Existing databases are never reset.");
            var migrations=db.Database.GetMigrations().ToArray(); db.GetService<IMigrator>().Migrate(migrations[13]);
            var hash=BCrypt.Net.BCrypt.HashPassword("C25Admin!2026"); db.Database.ExecuteSqlInterpolated($"UPDATE Users SET Password={hash}, IsDefaultPassword=0 WHERE UserID=1"); db.Database.Migrate();
            Check(db.Database.GetAppliedMigrations().Count()==migrations.Length,"R26",$"All {migrations.Length} migrations apply including upgrade from previous 14");
            Check(db.Users.Single(u=>u.UserID==1).Password==hash,"R02","Migration preserves a user-changed password");
            Check(db.Users.All(u=>u.Password!=null&&u.Password.StartsWith("$2")&&u.TempPasswordPlain==null),"R02","All seeds hashed; temporary plaintext empty");
            Check(db.Users.Single(u=>u.UserID==2).IsDefaultPassword,"R05","Unchanged default requires password change");
        }
        using(var context=new StafflyDbContext())
        {
            var repo=new UserRepository(context);
            Check(repo.AuthenticateUser("admin","C25Admin!2026")?.RoleID==1,"R01","Admin sign-in");
            Check(repo.AuthenticateUser("admin","123")==null,"ISS-06","Old default cannot bypass changed password");
            Check(repo.AuthenticateUser("manager","abc")?.RoleID==2&&repo.AuthenticateUser("staff","a1b2")?.RoleID==3,"R01","Manager and Staff sign-in");
            for(int i=0;i<5;i++) Check(repo.AuthenticateUser("staff","wrong")==null,"R03",$"Failed attempt {i+1} refused");
            Check(repo.AuthenticateUser("staff","a1b2")==null,"R03","Correct sixth attempt still locked");
            new AdminAccountsViewModel().ToggleAccountStatusCommand.Execute(new User { UserID=3, IsActive=true });
            Check(repo.AuthenticateUser("staff","a1b2")!=null,"R04","Admin unlock resets failure counter");
            new AdminAccountsViewModel().ToggleAccountStatusCommand.Execute(new User { UserID=3, IsActive=false });
            int before;using(var db=new StafflyDbContext()) before=db.AuditLogs.Count(a=>a.Action=="LOGIN"&&a.UserID==3);
            Check(repo.AuthenticateUser("staff","a1b2")==null,"R04","Disabled sign-in refused");
            using(var db=new StafflyDbContext()) Check(db.AuditLogs.Count(a=>a.Action=="LOGIN"&&a.UserID==3)==before,"R21","Disabled sign-in has no false success log");
            new AdminAccountsViewModel().ToggleAccountStatusCommand.Execute(new User { UserID=3, IsActive=true });
        }
        int parent=DepartmentService.Save(0,"C25 Parent",5,null), child=DepartmentService.Save(0,"C25 Child",5,parent), full=DepartmentService.Save(0,"C25 Full",1,null);
        DepartmentService.Save(child,"C25 Child Renamed",5,parent);
        using(var db=new StafflyDbContext()) Check(db.Departments.Single(d=>d.DepartmentID==child).ParentDepartmentID==parent&&db.Departments.Single(d=>d.DepartmentID==child).DepartmentName.EndsWith("Renamed"),"R09/R32","Create, rename and hierarchy persist");
        Refused(()=>DepartmentService.Save(parent,"C25 Parent",5,child),"R09","Hierarchy cycle refused");
        Refused(()=>DepartmentService.Save(0,"Bad parent",1,99999),"R09","Missing parent refused");
        var a=Employee("1001",2);a.EmployeeID=EmployeeOperations.Save(a,"Full-time");
        var b=Employee("1002",full);b.EmployeeID=EmployeeOperations.Save(b,"Part-time");
        var c=Employee("1003",2);c.EmployeeID=EmployeeOperations.Save(c,"Probationary");
        Check(a.EmployeeID>0&&b.EmployeeID>a.EmployeeID,"R10/R15","Identity generation and three contract types");
        Refused(()=>EmployeeOperations.Save(Employee("full",full),"Full-time"),"R07","Hire into full department refused");
        Refused(()=>EmployeeOperations.Transfer(a.EmployeeID,full),"R08","Transfer into full department refused");
        var young=Employee("young",2);young.DateOfBirth=DateTime.Today.AddYears(-18).AddDays(1);
        Refused(()=>EmployeeOperations.Save(young,"Full-time"),"R11","One day short of age 18 refused"); young.DateOfBirth=DateTime.Today.AddYears(-18);
        Check(EmployeeOperations.Validate(young,"Full-time")==null,"R11","Exact eighteenth birthday accepted");
        var invalid=Employee("invalid",2);invalid.Email="not-an-email";Refused(()=>EmployeeOperations.Save(invalid,"Full-time"),"R30","Malformed email refused on save path");
        var duplicate=Employee("duplicate",2);duplicate.Email=a.Email;Refused(()=>EmployeeOperations.Save(duplicate,"Full-time"),"R12","Duplicate email refused by SQL index");
        duplicate.Email="unique@example.test";duplicate.Phone=a.Phone;Refused(()=>EmployeeOperations.Save(duplicate,"Full-time"),"R12","Duplicate phone refused by SQL index");
        Refused(()=>DepartmentService.Save(full,"C25 Full",0,null),"R06","Limit below actual staff refused");
        EmployeeOperations.Transfer(a.EmployeeID,child);
        using(var db=new StafflyDbContext())
        {
            Check(db.Employees.Single(e=>e.EmployeeID==a.EmployeeID).DepartmentID==child&&db.TransferHistories.Count(t=>t.EmployeeID==a.EmployeeID&&t.FromDepartmentID==2&&t.ToDepartmentID==child)==1,"R13/R31","Transfer and history saved together");
            Check(db.Departments.Single(d=>d.DepartmentID==child).CurrentStaffCount==1&&db.Departments.Single(d=>d.DepartmentID==2).CurrentStaffCount==1,"R13","Both headcounts reconciled");
        }
        var resigned=Employee("resign",2);resigned.EmployeeID=EmployeeOperations.Save(resigned,"Full-time");
        using(var db=new StafflyDbContext()){db.Users.Add(new User { Username="c25-linked", Password=BCrypt.Net.BCrypt.HashPassword("C25Linked!"),RoleID=3,RoleName="Staff",EmployeeID=resigned.EmployeeID,IsActive=true });db.SaveChanges();}
        EmployeeOperations.Resign(resigned.EmployeeID);
        using(var db=new StafflyDbContext())
        {
            Check(db.Employees.Single(e=>e.EmployeeID==resigned.EmployeeID).Status=="Resigned"&&db.Contracts.Any(t=>t.EmployeeID==resigned.EmployeeID),"R14","Resignation preserves employee and contract");
            Check(!db.Users.Single(u=>u.EmployeeID==resigned.EmployeeID).IsActive,"R33","Linked account disabled on resignation");
        }
        AttendanceService.Save(new[]{Attendance(a.EmployeeID,child,1),Attendance(c.EmployeeID,2,2)},12,2026);
        AttendanceService.Save(new[]{Attendance(a.EmployeeID,child,1,"Absent")},12,2026);
        using(var db=new StafflyDbContext()) Check(db.Attendances.Count()==2&&db.Attendances.Single(r=>r.EmployeeID==a.EmployeeID).Status=="Absent","R16/ISS-12","Partial re-import preserves other department");
        Refused(()=>AttendanceService.Save(new[]{Attendance(a.EmployeeID,child,1),Attendance(a.EmployeeID,child,1)},12,2026),"R16","Duplicate attendance refused");
        Refused(()=>AttendanceService.Save(new[]{Attendance(a.EmployeeID,child,1)},11,2026),"R16/ISS-18","Wrong target period refused");
        Refused(()=>AttendanceService.Save(new[]{Attendance(a.EmployeeID,child,1,"Bad")},12,2026),"R16","Unknown status refused");
        Refused(()=>AttendanceService.Save(new[]{Attendance(99999,child,1)},12,2026),"R16","Unknown employee refused");
        using(var db=new StafflyDbContext()){var row=db.Attendances.Single(r=>r.EmployeeID==a.EmployeeID);row.IsLocked=true;db.SaveChanges();}
        Refused(()=>AttendanceService.Save(new[]{Attendance(a.EmployeeID,child,1)},12,2026),"R16","Locked attendance preserved");
        using(var db=new StafflyDbContext()) Check(db.AuditLogs.Count(l=>l.Action=="IMPORT_ATTENDANCE")==2,"R21/ISS-16","Only successful attendance imports get success logs");
        var payroll=new PayrollService();var valid=PayrollFile("payroll-valid",new object[]{c.EmployeeID,5000000m,100000m,50000m});
        Check(payroll.ImportPayrollExcel(valid,2,12,2026,3)==null,"R17/R18","Valid payroll submitted");
        using(var db=new StafflyDbContext()) Check(db.EmployeePayrolls.Single().TotalSalary==5050000m&&db.DepartmentPayrollStatuses.Single().Status=="Pending","R17/R18","Computed salary and Pending status correct");
        var dup=PayrollFile("payroll-duplicate",new object[]{c.EmployeeID,1m,0m,0m},new object[]{c.EmployeeID,2m,0m,0m});
        Check(payroll.ImportPayrollExcel(dup,2,12,2026,3)?.Contains("duplicate")==true,"R17","Duplicate payroll employee refused");
        using(var db=new StafflyDbContext()) Check(db.EmployeePayrolls.Single().BasicSalary==5000000m,"R25","Failed re-import rolls back prior deletion");
        var bad=PayrollFile("payroll-invalid",new object[]{c.EmployeeID,"bad-number",0m,0m});Check(payroll.ImportPayrollExcel(bad,2,12,2026,3)!=null,"R17","Invalid amount refused");
        using(var db=new StafflyDbContext()){var status=db.DepartmentPayrollStatuses.Single();status.Status="Approved";status.ApprovedBy=2;db.SaveChanges();}
        Check(payroll.ImportPayrollExcel(valid,2,12,2026,3)?.Contains("APPROVED")==true,"R19","Approved sheet cannot be re-imported");
        using(var db=new StafflyDbContext()){var status=db.DepartmentPayrollStatuses.Single();status.Status="Rejected";status.RejectReason="C25 test correction";db.SaveChanges();}
        Check(payroll.ImportPayrollExcel(valid,2,12,2026,3)==null,"R18","Rejected sheet can be resubmitted");
        using(var db=new StafflyDbContext()) Check(db.DepartmentPayrollStatuses.Single().RejectReason==null&&db.DepartmentPayrollStatuses.Single().Status=="Pending","R18","Resubmission clears rejection reason");
        int employeesBefore;using(var db=new StafflyDbContext()) employeesBefore=db.Employees.Count();
        Sql("CREATE TRIGGER C25_ContractFault ON Contracts AFTER INSERT AS BEGIN THROW 51002, 'Injected test write failure', 1; END");
        try{Refused(()=>EmployeeOperations.Save(Employee("rollback",2),"Full-time"),"R25","Forced second-step contract write failure aborts employee creation");}finally{Sql("DROP TRIGGER C25_ContractFault");}
        using(var db=new StafflyDbContext()) Check(db.Employees.Count()==employeesBefore,"R25","No partial employee after forced failure");
        Refused(()=>Sql("UPDATE AuditLogs SET Detail=N'changed' WHERE LogID=(SELECT MIN(LogID) FROM AuditLogs)"),"R23","Audit UPDATE refused by SQL Server");
        Refused(()=>Sql("DELETE FROM AuditLogs WHERE LogID=(SELECT MIN(LogID) FROM AuditLogs)"),"R23","Audit DELETE refused by SQL Server");
        using(var db=new StafflyDbContext()) Check(db.AuditLogs.Any(l=>l.Action=="DB_ADDED_TransferHistory")&&db.AuditLogs.Any(l=>l.Action=="DB_MODIFIED_User"),"R21","Atomic automatic audit covers transfers and user changes");
        var audit=new AdminAuditLogsViewModel();audit.SearchText="IMPORT_ATTENDANCE";audit.ApplyFilterCommand.Execute(null);Check(audit.LogsList.Count==2,"R22","Audit search returns matching entries");
        var pdf=Path.Combine(Output,"audit-export.pdf");AuditPdfService.Export(pdf,audit.LogsList);using(var document=PdfSharp.Pdf.IO.PdfReader.Open(pdf)) Check(document.PageCount>0,"R34","Audit export is a readable PDF");
        var backup=DatabaseBackupService.SuggestedPath();DatabaseBackupService.Backup(backup);var restoredName=connection.InitialCatalog+"Restored";DatabaseBackupService.RestoreAsNewDatabase(backup,restoredName);
        var restoredConnection=new SqlConnectionStringBuilder(DatabaseConfig.ConnectionString){InitialCatalog=restoredName};
        using(var restored=new StafflyDbContext(new DbContextOptionsBuilder<StafflyDbContext>().UseSqlServer(restoredConnection.ConnectionString).Options)) Check(restored.Employees.Count()==employeesBefore&&restored.AuditLogs.Any()&&restored.TransferHistories.Count()==1,"R35","Native backup restores employee, audit and transfer data into separate database");
        Refused(()=>DatabaseBackupService.RestoreAsNewDatabase(backup,connection.InitialCatalog),"R35","Restore cannot overwrite current database");
        UserSession.Instance.RoleID=2;var timer=Stopwatch.StartNew();var dashboard=new HRDashboardViewModel();timer.Stop();
        Results.Add(new{id="R24",measurement="Dashboard ViewModel query/series load",milliseconds=timer.Elapsed.TotalMilliseconds,employeeCount=employeesBefore});
        Check(timer.Elapsed.TotalSeconds<2,"R24",$"Dashboard load {timer.Elapsed.TotalMilliseconds:F0} ms on small local fixture; not a load test");
        Check(dashboard.CapacityWarning.Contains("C25 Full"),"R36","Active dashboard highlights full department");
        Check(dashboard.TotalStaffCount==employeesBefore-1,"R20","Dashboard excludes resigned employee");
        timer.Restart(); var matches = new EmployeeRepository().SearchEmployees("C25 Test"); timer.Stop();
        Results.Add(new { id="R24-Search", measurement="SQL employee search", milliseconds=timer.Elapsed.TotalMilliseconds, matches=matches.Count });
        Check(matches.Count>0 && timer.Elapsed.TotalSeconds<2,"R24-Search",$"Employee search {timer.Elapsed.TotalMilliseconds:F0} ms on small local fixture; not a load test");
        foreach (var rendered in WpfRendering.Run(Output))
        {
            Results.Add(new { id="R24-UI", screen=rendered.Screen, milliseconds=rendered.Milliseconds, width=1250, height=700 });
            Check(rendered.Milliseconds < 2000, "R24-UI", $"{rendered.Screen} constructed, queried and rendered in {rendered.Milliseconds:F0} ms on this fixture");
        }
        using(var db=new StafflyDbContext())
        {
            foreach(var role in new[] { 2, 3 }) db.Users.Add(new User { Username=role==2?"c25-manager":"c25-staff", Password=BCrypt.Net.BCrypt.HashPassword("C25Demo!2026"), RoleID=role, RoleName=role==2?"Manager":"Staff", IsActive=true });
            db.SaveChanges();
        }
        File.WriteAllText(Path.Combine(Output,"database-name.txt"),connection.InitialCatalog);Console.WriteLine($"Completed {Results.Count} assertions/measurements; database {connection.InitialCatalog}");
    }
}
