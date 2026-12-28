using System.Globalization;
using StafflyApp.Models;

namespace StafflyApp.Helpers;

public static class AttendanceImportRules
{
    public static bool TryReadDate(object? value, out DateTime date)
    {
        if (value is DateTime typedDate)
        {
            date = typedDate.Date;
            return true;
        }
        if (value is double serial)
        {
            try { date = DateTime.FromOADate(serial).Date; return true; }
            catch (ArgumentException) { date = default; return false; }
        }
        return DateTime.TryParseExact(value?.ToString()?.Trim(),
            new[] { "d/M/yyyy", "dd/MM/yyyy", "yyyy-MM-dd", "d-M-yyyy", "dd-MM-yyyy" },
            CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
    }

    public static void Validate(IList<AttendanceImportModel> records, int month, int year)
    {
        var duplicates = records.GroupBy(r => (r.EmployeeID, r.Date.Date))
            .Where(g => g.Count() > 1).Select(g => g.Key).ToHashSet();
        foreach (var record in records)
        {
            var errors = new List<string>();
            if (!record.DepartmentID.HasValue) errors.Add("Employee not found or inactive");
            if (record.Date == default || record.Date.Month != month || record.Date.Year != year)
                errors.Add("Date must be in the selected month and year");
            if (record.Status != "Late" && record.Status != "Absent") errors.Add("Status must be Late or Absent");
            if (duplicates.Contains((record.EmployeeID, record.Date.Date))) errors.Add("Duplicate employee/date");
            record.ErrorMessage = string.Join("; ", errors);
            record.IsValid = errors.Count == 0;
        }
    }

    public static bool Matches(Attendance existing, AttendanceImportModel incoming) =>
        existing.EmployeeID == incoming.EmployeeID && existing.Date.Date == incoming.Date.Date;
}
