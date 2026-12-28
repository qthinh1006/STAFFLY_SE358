using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;
using OfficeOpenXml;
using StafflyApp.Data;
using StafflyApp.Data.Repositories;
using StafflyApp.Helpers;
using StafflyApp.Models;
using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace StafflyApp.ViewModels
{
    public partial class AttendanceImportViewModel : ObservableObject
    {
        public event Action? OnImportSuccess;

        [ObservableProperty] private string _excelFilePath = "No file selected...";
        [ObservableProperty] private bool _isDataLoaded = false;
        [ObservableProperty] private int _selectedMonth = DateTime.Now.Month;
        [ObservableProperty] private int _selectedYear = DateTime.Now.Year;

        public ObservableCollection<AttendanceImportModel> ImportedAttendanceRecords { get; set; } = new();

        public AttendanceImportViewModel()
        {
            ExcelPackage.License.SetNonCommercialPersonal("StafflyApp");
        }

        partial void OnSelectedMonthChanged(int value) => ClearPreview();
        partial void OnSelectedYearChanged(int value) => ClearPreview();

        private void ClearPreview()
        {
            ImportedAttendanceRecords.Clear();
            IsDataLoaded = false;
        }

        [RelayCommand]
        private async Task SelectExcelFile()
        {
            var ofd = new OpenFileDialog { Filter = "Excel Files|*.xlsx" };
            if (ofd.ShowDialog() == true)
            {
                ExcelFilePath = ofd.FileName;
                ClearPreview();
                await Task.Run(() => ReadExcelData(ExcelFilePath));
            }
        }

        private void ReadExcelData(string filePath)
        {
            try
            {
                using (var db = new StafflyDbContext())
                {
                    var allEmployees = db.Employees.Include(e => e.Department).Where(e => e.Status != "Resigned").ToList();

                    using (var package = new ExcelPackage(new FileInfo(filePath)))
                    {
                        if (package.Workbook.Worksheets.Count == 0 || package.Workbook.Worksheets[0].Dimension == null)
                            throw new InvalidDataException("The workbook is empty.");
                        var worksheet = package.Workbook.Worksheets[0];
                        int totalRows = worksheet.Dimension.Rows;

                        for (int row = 2; row <= totalRows; row++)
                        {
                            if (Enumerable.Range(1, 4).All(c => string.IsNullOrWhiteSpace(worksheet.Cells[row, c].Text))) continue;
                            int.TryParse(worksheet.Cells[row, 1].Value?.ToString(), out int empId);
                            AttendanceImportRules.TryReadDate(worksheet.Cells[row, 3].Value, out DateTime date);
                            string status = worksheet.Cells[row, 4].Text.Trim();

                            var employee = allEmployees.FirstOrDefault(e => e.EmployeeID == empId);

                            Application.Current.Dispatcher.Invoke(() => ImportedAttendanceRecords.Add(new AttendanceImportModel
                            {
                                EmployeeID = empId,
                                EmployeeName = employee?.FullName ?? "Unknown",
                                Date = date,
                                Status = status,
                                DepartmentName = employee?.Department?.DepartmentName ?? "Unknown",
                                DepartmentID = employee?.DepartmentID,
                                IsValid = employee != null
                            }));
                        }
                    }
                }
                Application.Current.Dispatcher.Invoke(() =>
                {
                    AttendanceImportRules.Validate(ImportedAttendanceRecords, SelectedMonth, SelectedYear);
                    var validated = ImportedAttendanceRecords.ToList();
                    ImportedAttendanceRecords.Clear();
                    foreach (var record in validated) ImportedAttendanceRecords.Add(record);
                    IsDataLoaded = ImportedAttendanceRecords.Any() && ImportedAttendanceRecords.All(r => r.IsValid);
                    if (!IsDataLoaded)
                        MessageBox.Show("No data saved. Fix all highlighted rows, dates, statuses and duplicate employee/date pairs, then reload the file.", "Invalid attendance file");
                });
            }
            catch (Exception ex) { MessageBox.Show("Error reading file: " + ex.Message, "Import Error", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        [RelayCommand]
        private void SaveAttendance()
        {
            try
            {
                using (var db = new StafflyDbContext())
                {
                    var validRecords = ImportedAttendanceRecords.ToList();
                    AttendanceImportRules.Validate(validRecords, SelectedMonth, SelectedYear);
                    var employeeIds = validRecords.Select(r => r.EmployeeID).Distinct().ToList();
                    var activeIds = db.Employees.Where(e => employeeIds.Contains(e.EmployeeID) && e.Status != "Resigned")
                        .Select(e => e.EmployeeID).ToHashSet();
                    if (!validRecords.Any() || validRecords.Any(r => !r.IsValid || !activeIds.Contains(r.EmployeeID)))
                    {
                        MessageBox.Show("No data saved. Reload a valid file for the selected period.", "Validation error");
                        return;
                    }

                    using var transaction = db.Database.BeginTransaction();
                    {
                        var monthStart = new DateTime(SelectedYear, SelectedMonth, 1);
                        var monthEnd = monthStart.AddMonths(1);
                        var existing = db.Attendances.Where(a => employeeIds.Contains(a.EmployeeID)
                            && a.Date >= monthStart && a.Date < monthEnd).ToList();
                        if (existing.Any(a => a.IsLocked && validRecords.Any(r => AttendanceImportRules.Matches(a, r))))
                        {
                            MessageBox.Show("No data saved. The import would replace locked attendance records.", "Attendance locked");
                            return;
                        }
                        db.Attendances.RemoveRange(existing.Where(a => validRecords.Any(r => AttendanceImportRules.Matches(a, r))));

                        foreach (var item in validRecords)
                        {
                            db.Attendances.Add(new Attendance
                            {
                                EmployeeID = item.EmployeeID,
                                Date = item.Date.Date,
                                Status = item.Status?.Trim() 
                            });
                        }

                        db.SaveChanges();
                        transaction.Commit();
                        UserRepository.LogAction(UserSession.Instance.UserID, "IMPORT_ATTENDANCE",
                            $"Imported {validRecords.Count} employee/date records for {SelectedMonth}/{SelectedYear}; unrelated entries preserved.");
                    }
                }

                MessageBox.Show("Attendance records imported successfully!", "Success", MessageBoxButton.OK, MessageBoxImage.Information);

                ImportedAttendanceRecords.Clear();
                IsDataLoaded = false;

                OnImportSuccess?.Invoke();

                MaterialDesignThemes.Wpf.DialogHost.CloseDialogCommand.Execute(null, null);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error saving data: " + ex.Message, "Database Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
