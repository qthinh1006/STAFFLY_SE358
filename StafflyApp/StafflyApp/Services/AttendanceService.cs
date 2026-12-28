using System.Data;
using Microsoft.EntityFrameworkCore;
using StafflyApp.Data;
using StafflyApp.Helpers;
using StafflyApp.Models;

namespace StafflyApp.Services;

public static class AttendanceService
{
    public static void Save(IList<AttendanceImportModel> records, int month, int year)
    {
        if (month < 1 || month > 12 || year < 2000 || year > 9998) throw new InvalidOperationException("Select a valid attendance period.");
        AttendanceImportRules.Validate(records, month, year);
        if (records.Count == 0 || records.Any(r => !r.IsValid)) throw new InvalidOperationException("Fix every invalid attendance row before saving.");
        using var db = new StafflyDbContext();
        using var transaction = db.Database.BeginTransaction(IsolationLevel.Serializable);
        var ids = records.Select(r => r.EmployeeID).Distinct().ToList();
        if (db.Employees.Count(e => ids.Contains(e.EmployeeID) && e.Status != "Resigned") != ids.Count)
            throw new InvalidOperationException("An imported employee is missing or resigned. Reload the file.");
        var start = new DateTime(year, month, 1); var end = start.AddMonths(1);
        var existing = db.Attendances.Where(a => ids.Contains(a.EmployeeID) && a.Date >= start && a.Date < end).ToList();
        var replacements = existing.Where(a => records.Any(r => AttendanceImportRules.Matches(a, r))).ToList();
        if (replacements.Any(a => a.IsLocked)) throw new InvalidOperationException("Locked attendance records cannot be replaced.");
        db.Attendances.RemoveRange(replacements);
        db.Attendances.AddRange(records.Select(r => new Attendance { EmployeeID = r.EmployeeID, Date = r.Date.Date, Status = r.Status }));
        db.AuditLogs.Add(new AuditLog { UserID = UserSession.Instance.UserID, Action = "IMPORT_ATTENDANCE",
            Detail = $"Imported {records.Count} employee/date records for {month}/{year}; unrelated records preserved.", Timestamp = DateTime.Now });
        db.SaveChanges(); transaction.Commit();
    }
}
