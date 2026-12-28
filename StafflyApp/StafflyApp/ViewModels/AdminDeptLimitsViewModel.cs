using System.Collections.ObjectModel;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using StafflyApp.Data;
using StafflyApp.Models;
using StafflyApp.Services;

namespace StafflyApp.ViewModels;

public partial class AdminDeptLimitsViewModel : ObservableObject
{
    [ObservableProperty] private ObservableCollection<Department> _adminDeptCapacityList = new();
    [ObservableProperty] private string _newDepartmentName = string.Empty;
    [ObservableProperty] private int _newHeadcountLimit = 10;
    [ObservableProperty] private int? _newParentDepartmentID;
    public AdminDeptLimitsViewModel() => LoadDeptLimitsData();

    [RelayCommand]
    public void LoadDeptLimitsData()
    {
        try { using var db = new StafflyDbContext(); AdminDeptCapacityList = new(db.Departments.OrderBy(d => d.DepartmentID).ToList()); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Department load failed"); }
    }

    [RelayCommand]
    private void SaveDeptLimitData(Department department)
    {
        if (department == null) return;
        try { DepartmentService.Save(department.DepartmentID, department.DepartmentName, department.HeadcountLimit, department.ParentDepartmentID); }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Department validation"); }
        LoadDeptLimitsData();
    }

    [RelayCommand]
    private void AddDepartment()
    {
        try
        {
            DepartmentService.Save(0, NewDepartmentName, NewHeadcountLimit, NewParentDepartmentID);
            NewDepartmentName = string.Empty; NewParentDepartmentID = null; LoadDeptLimitsData();
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Department validation"); }
    }

    [RelayCommand]
    private async Task BackupDatabase()
    {
        try
        {
            var path = Microsoft.VisualBasic.Interaction.InputBox("Backup file path on the SQL Server host (not the client computer).", "Database backup", DatabaseBackupService.SuggestedPath());
            if (string.IsNullOrWhiteSpace(path)) return;
            await Task.Run(() => DatabaseBackupService.Backup(path));
            MessageBox.Show("Backup completed on the SQL Server host: " + path, "Backup completed");
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Backup failed"); }
    }

    [RelayCommand]
    private async Task RestoreDatabase()
    {
        try
        {
            var path = Microsoft.VisualBasic.Interaction.InputBox("Existing backup file path on the SQL Server host.", "Restore database");
            if (string.IsNullOrWhiteSpace(path)) return;
            var name = Microsoft.VisualBasic.Interaction.InputBox("Restore into a NEW database. Existing databases cannot be overwritten.", "New database name", "STAFFLY_Restored_" + DateTime.Now.ToString("yyyyMMddHHmmss"));
            if (string.IsNullOrWhiteSpace(name)) return;
            await Task.Run(() => DatabaseBackupService.RestoreAsNewDatabase(path, name));
            MessageBox.Show("Restored as " + name + ". Update the connection setting to use it; the current database was preserved.", "Restore completed");
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "Restore failed"); }
    }
}
