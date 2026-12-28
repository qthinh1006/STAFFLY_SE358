using StafflyApp.Helpers;
using StafflyApp.Models;

int assertions = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new Exception(name);
    assertions++;
}
AttendanceImportModel Row(int employee = 1, int day = 2, string status = "Late") =>
    new() { EmployeeID = employee, DepartmentID = 2, Date = new DateTime(2026, 12, day), Status = status };

Check(AttendanceImportRules.TryReadDate("02/12/2026", out var date) && date == new DateTime(2026, 12, 2), "Vietnamese date is unambiguous");
Check(AttendanceImportRules.TryReadDate(46358d, out date) && date == DateTime.FromOADate(46358), "Excel numeric date");
Check(AttendanceImportRules.TryReadDate(new DateTime(2026, 12, 2, 15, 0, 0), out date) && date.Hour == 0, "Typed date normalised");
Check(!AttendanceImportRules.TryReadDate("31/02/2026", out _), "Impossible date refused");
Check(!AttendanceImportRules.TryReadDate(double.MaxValue, out _), "Invalid serial refused");
var rows = new List<AttendanceImportModel> { Row(), Row(2, 3, "Absent") };
AttendanceImportRules.Validate(rows, 12, 2026);
Check(rows.All(r => r.IsValid), "Valid batch accepted");
AttendanceImportRules.Validate(rows, 11, 2026);
Check(rows.All(r => !r.IsValid), "Wrong period refused");
rows = new() { Row(), Row() };
AttendanceImportRules.Validate(rows, 12, 2026);
Check(rows.All(r => !r.IsValid), "Both duplicates marked invalid");
rows = new() { Row(status: "Present"), Row(2) };
rows[1].DepartmentID = null;
AttendanceImportRules.Validate(rows, 12, 2026);
Check(!rows[0].IsValid && !rows[1].IsValid, "Bad status and missing employee refused");
var existing = new[] {
    new Attendance { EmployeeID = 1, Date = new DateTime(2026, 12, 2) },
    new Attendance { EmployeeID = 1, Date = new DateTime(2026, 12, 3) },
    new Attendance { EmployeeID = 2, Date = new DateTime(2026, 12, 2) }
};
var replaced = existing.Where(a => AttendanceImportRules.Matches(a, Row())).ToList();
Check(replaced.Count == 1 && replaced[0] == existing[0], "Partial import preserves other employees and dates");
Check(!AttendanceImportRules.Matches(new Attendance { EmployeeID = 1, Date = new DateTime(2026, 11, 2) }, Row()), "Different month preserved");
Console.WriteLine($"PASS: {assertions} attendance regression assertions. No database was modified.");
