using System.Data;
using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using StafflyApp.Data;
using StafflyApp.Models;

namespace StafflyApp.Services;

public static class EmployeeOperations
{
    public static string? Validate(Employee employee, string contractType, DateTime? today = null)
    {
        if (string.IsNullOrWhiteSpace(employee.FullName)) return "Employee name is required.";
        if (!MailAddress.TryCreate(employee.Email, out var email) || email.Address != employee.Email?.Trim())
            return "Enter a valid email address.";
        if (!employee.DateOfBirth.HasValue || employee.DateOfBirth.Value.Date > (today ?? DateTime.Today).Date.AddYears(-18))
            return "Employee must be at least 18 years old; date of birth is required.";
        if (employee.DepartmentID is null or <= 0) return "Select a department.";
        if (!new[] { "Full-time", "Part-time", "Probationary" }.Contains(contractType)) return "Select a valid contract type.";
        if (!new[] { "Active", "Probation", "Inactive", "Resigned", "On-leave" }.Contains(employee.Status)) return "Invalid employee status.";
        return null;
    }

    public static int Save(Employee input, string contractType)
    {
        var error = Validate(input, contractType);
        if (error != null) throw new InvalidOperationException(error);
        using var db = new StafflyDbContext();
        using var transaction = db.Database.BeginTransaction(IsolationLevel.Serializable);
        var existing = input.EmployeeID == 0 ? null : db.Employees.Single(e => e.EmployeeID == input.EmployeeID);
        int? oldDepartment = existing?.DepartmentID;
        var department = db.Departments.SingleOrDefault(d => d.DepartmentID == input.DepartmentID)
            ?? throw new InvalidOperationException("Department does not exist.");
        int count = db.Employees.Count(e => e.DepartmentID == input.DepartmentID && e.Status != "Resigned" && e.EmployeeID != input.EmployeeID);
        if (input.Status != "Resigned" && count >= department.HeadcountLimit)
            throw new InvalidOperationException("The target department has reached its headcount limit.");
        var employee = existing ?? new Employee();
        employee.FullName = input.FullName.Trim(); employee.Email = input.Email.Trim(); employee.Phone = input.Phone?.Trim() ?? "";
        employee.Address = input.Address ?? ""; employee.DateOfBirth = input.DateOfBirth?.Date;
        employee.DepartmentID = input.DepartmentID; employee.Status = input.Status;
        employee.Position = input.Position; employee.StartDate = input.StartDate;
        if (existing == null) db.Employees.Add(employee);
        db.SaveChanges();
        var contract = db.Contracts.FirstOrDefault(c => c.EmployeeID == employee.EmployeeID);
        if (contract == null)
        {
            contract = new Contract { EmployeeID = employee.EmployeeID, BasicSalary = 5000000, SignDate = DateTime.Today };
            db.Contracts.Add(contract);
        }
        contract.ContractType = contractType;
        if (existing != null && oldDepartment != input.DepartmentID)
            db.TransferHistories.Add(new TransferHistory { EmployeeID = employee.EmployeeID, FromDepartmentID = oldDepartment,
                ToDepartmentID = input.DepartmentID, TransferDate = DateTime.Now });
        if (input.Status == "Resigned")
            foreach (var user in db.Users.Where(u => u.EmployeeID == employee.EmployeeID)) user.IsActive = false;
        db.SaveChanges();
        RefreshCount(db, input.DepartmentID);
        if (oldDepartment != input.DepartmentID) RefreshCount(db, oldDepartment);
        db.SaveChanges();
        transaction.Commit();
        return employee.EmployeeID;
    }

    public static void Transfer(int employeeId, int targetDepartment)
    {
        using var db = new StafflyDbContext();
        var employee = db.Employees.AsNoTracking().Single(e => e.EmployeeID == employeeId);
        if (employee.DepartmentID == targetDepartment) throw new InvalidOperationException("Select a different department.");
        if (employee.Status == "Resigned") throw new InvalidOperationException("A resigned employee cannot be transferred.");
        var contract = db.Contracts.FirstOrDefault(c => c.EmployeeID == employeeId)?.ContractType ?? "Full-time";
        employee.DepartmentID = targetDepartment;
        Save(employee, contract);
    }

    public static void Resign(int employeeId)
    {
        using var db = new StafflyDbContext();
        using var transaction = db.Database.BeginTransaction(IsolationLevel.Serializable);
        var employee = db.Employees.Single(e => e.EmployeeID == employeeId);
        employee.Status = "Resigned";
        foreach (var user in db.Users.Where(u => u.EmployeeID == employeeId)) user.IsActive = false;
        db.SaveChanges(); RefreshCount(db, employee.DepartmentID); db.SaveChanges();
        transaction.Commit();
    }

    private static void RefreshCount(StafflyDbContext db, int? departmentId)
    {
        if (!departmentId.HasValue) return;
        var department = db.Departments.Find(departmentId.Value);
        if (department != null) department.CurrentStaffCount = db.Employees.Count(e => e.DepartmentID == departmentId && e.Status != "Resigned");
    }
}
