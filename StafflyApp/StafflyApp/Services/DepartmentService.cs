using System.Data;
using Microsoft.EntityFrameworkCore;
using StafflyApp.Data;
using StafflyApp.Models;

namespace StafflyApp.Services;

public static class DepartmentService
{
    public static int Save(int id, string name, int limit, int? parentId)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new InvalidOperationException("Department name is required.");
        if (limit < 0) throw new InvalidOperationException("Headcount limit cannot be negative.");
        using var db = new StafflyDbContext();
        using var transaction = db.Database.BeginTransaction(IsolationLevel.Serializable);
        var department = id == 0 ? new Department() : db.Departments.Single(d => d.DepartmentID == id);
        int count = id == 0 ? 0 : db.Employees.Count(e => e.DepartmentID == id && e.Status != "Resigned");
        if (limit < count) throw new InvalidOperationException("Limit cannot be lower than current headcount.");
        if (db.Departments.Any(d => d.DepartmentName == name.Trim() && d.DepartmentID != id))
            throw new InvalidOperationException("Department name already exists.");
        var visited = new HashSet<int>();
        int? cursor = parentId;
        while (cursor.HasValue)
        {
            if (cursor == id || !visited.Add(cursor.Value)) throw new InvalidOperationException("Department hierarchy cannot contain a cycle.");
            cursor = (db.Departments.SingleOrDefault(d => d.DepartmentID == cursor.Value)
                ?? throw new InvalidOperationException("Parent department does not exist.")).ParentDepartmentID;
        }
        department.DepartmentName = name.Trim(); department.HeadcountLimit = limit;
        department.CurrentStaffCount = count; department.ParentDepartmentID = parentId;
        if (id == 0) db.Departments.Add(department);
        db.SaveChanges(); transaction.Commit(); return department.DepartmentID;
    }
}
