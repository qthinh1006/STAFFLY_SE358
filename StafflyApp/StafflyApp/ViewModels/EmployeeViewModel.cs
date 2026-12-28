using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.AspNetCore.Http.Internal;
using Microsoft.EntityFrameworkCore;
using StafflyApp.Data;
using StafflyApp.Data.Repositories;
using StafflyApp.Models;
using StafflyApp.Services;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace StafflyApp.ViewModels
{
    public partial class EmployeeViewModel : ObservableObject
    {
        private readonly EmployeeRepository _repository;
        private List<Employee> _allEmployeesMaster = new();

        // Danh mục chuẩn hiển thị trên ComboBox lọc hợp đồng
        public List<string> ContractTypes { get; } = new List<string> { "All", "Full-time", "Part-time", "Probationary" };

        [ObservableProperty] private ObservableCollection<Employee> _employees = new();
        [ObservableProperty] private ObservableCollection<Department> _departments = new();
        [ObservableProperty] private string _searchText = string.Empty;
        [ObservableProperty] private Department _selectedFilterDepartment;
        [ObservableProperty] private string _selectedFilterContractType = "All";
        [ObservableProperty] private int _totalEmployees;
        [ObservableProperty] private int _activeEmployees;
        [ObservableProperty] private bool _isDialogOpen = false;
        [ObservableProperty] private bool _isTransferMode = false;
        [ObservableProperty] private Employee _editingEmployee = new();
        [ObservableProperty] private Department? _selectedTargetDept;
        [ObservableProperty] private string _formTitle = "ADD EMPLOYEE";

        [ObservableProperty] private bool _isManager;
        [ObservableProperty] private bool _isStaff;
        [ObservableProperty] private bool _canEditDepartment;

        [ObservableProperty] private bool _isListViewVisible = true;
        [ObservableProperty] private bool _isProfileViewVisible = false;
        [ObservableProperty] private bool _isEditMode = false;
        [ObservableProperty] private bool _isNotEditMode = true;
        [ObservableProperty] private Employee _selectedEmployee = new();
        [ObservableProperty] private ObservableCollection<Employee> _departmentColleagues = new();
        [ObservableProperty] private string _selectedContractType = "Full-time";

        public EmployeeViewModel()
        {
            _repository = new EmployeeRepository();
            var currentUser = StafflyApp.Helpers.UserSession.Instance;
            IsManager = currentUser.RoleID == 2;
            IsStaff = currentUser.RoleID == 3;
            _ = LoadData();
        }

        [RelayCommand]
        public async Task LoadData()
        {
            try
            {
                var list = await Task.Run(() => _repository.GetAllEmployees());
                _allEmployeesMaster = list.Where(e => string.IsNullOrEmpty(e.Status) || !e.Status.Equals("Resigned", StringComparison.OrdinalIgnoreCase)).ToList();

                using (var db = new StafflyDbContext())
                {
                    var deptList = await Task.Run(() => db.Departments.ToList());
                    var contractList = await Task.Run(() => db.Contracts.ToList());
                    foreach (var emp in _allEmployeesMaster)
                    {
                        var matchingDept = deptList.FirstOrDefault(d => d.DepartmentID == emp.DepartmentID);
                        emp.DepartmentName = matchingDept != null ? matchingDept.DepartmentName : "No Department";
                        var matchingContract = contractList.FirstOrDefault(c => c.EmployeeID == emp.EmployeeID);
                        emp.ContractType = matchingContract != null ? matchingContract.ContractType : "Full-time";
                    }
                    Departments.Clear();
                    foreach (var dept in deptList) Departments.Add(dept);
                }
                ApplyFilter();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Data loading failed: " + ex.Message, "System Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        partial void OnSearchTextChanged(string value) => ApplyFilter();
        partial void OnSelectedFilterDepartmentChanged(Department value) => ApplyFilter();
        partial void OnSelectedFilterContractTypeChanged(string value) => ApplyFilter();

        [RelayCommand]
        private void ApplyFilter()
        {
            var filtered = string.IsNullOrWhiteSpace(SearchText)
                ? _allEmployeesMaster
                : _allEmployeesMaster.Where(e =>
                    e.EmployeeID.ToString().Contains(SearchText.Trim()) ||
                    (e.FullName != null && e.FullName.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase)) ||
                    (e.Phone != null && e.Phone.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase)) ||
                    (e.Email != null && e.Email.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase)) ||
                    (e.DepartmentName != null && e.DepartmentName.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase)) ||
                    (e.Position != null && e.Position.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase)) ||
                    (e.Status != null && e.Status.Contains(SearchText.Trim(), StringComparison.OrdinalIgnoreCase))
                ).ToList();

            if (SelectedFilterDepartment != null && SelectedFilterDepartment.DepartmentID > 0)
            {
                filtered = filtered.Where(e => e.DepartmentID == SelectedFilterDepartment.DepartmentID).ToList();
            }

            if (!string.IsNullOrEmpty(SelectedFilterContractType) && !SelectedFilterContractType.Equals("All", StringComparison.OrdinalIgnoreCase))
            {
                filtered = filtered.Where(e => {
                    if (string.IsNullOrEmpty(e.ContractType)) return false;
                    string targetFilter = SelectedFilterContractType.Replace("ary", "");
                    return e.ContractType.Contains(targetFilter, StringComparison.OrdinalIgnoreCase);
                }).ToList();
            }

            // Đồng bộ bộ đếm danh sách
            Employees.Clear();
            foreach (var emp in filtered) Employees.Add(emp);

            TotalEmployees = filtered.Count;
            ActiveEmployees = filtered.Count(e => e.Status?.ToUpper() == "ACTIVE" || e.Status == "Working" || e.Status?.ToUpper() == "PROBATION");
        }
        // ===================================================================
        // RESET TOÀN BỘ BỘ LỌC VỀ TRẠNG THÁI BAN ĐẦU
        // Xóa sạch chữ tìm kiếm, trả ComboBox về "All" và hiển thị lại toàn bộ nhân sự
        // ===================================================================
        [RelayCommand]
        private void ResetFilter()
        {
            // 1. Giải phóng chuỗi văn bản gõ tìm kiếm
            SearchText = string.Empty;

            // 2. Reset ComboBox phòng ban về trạng thái không chọn (Null)
            SelectedFilterDepartment = null;

            // 3. Đưa ComboBox loại hợp đồng về mặc định hiển thị tất cả
            SelectedFilterContractType = "All";

            // 4. Gọi lại hàm ApplyFilter() để ép ứng dụng nạp lại danh sách Master tổng
            ApplyFilter();
        }

        [RelayCommand]
        private void ViewProfile(Employee emp)
        {
            if (emp == null) return;

            try
            {
                using (var db = new StafflyDbContext())
                {
                    var fullEmp = db.Employees.FirstOrDefault(e => e.EmployeeID == emp.EmployeeID);
                    if (fullEmp == null) return;

                    var dept = db.Departments.FirstOrDefault(d => d.DepartmentID == fullEmp.DepartmentID);
                    var contract = db.Contracts.FirstOrDefault(c => c.EmployeeID == emp.EmployeeID);

                    fullEmp.DepartmentName = dept?.DepartmentName ?? "No Department";

                    SelectedContractType = contract?.ContractType ?? "Full-time";
                    SelectedEmployee = fullEmp;

                    var colleagues = _allEmployeesMaster.Where(e => e.DepartmentID == fullEmp.DepartmentID && e.EmployeeID != fullEmp.EmployeeID).ToList();
                    DepartmentColleagues = new ObservableCollection<Employee>(colleagues);
                }

                OnPropertyChanged(nameof(SelectedEmployee));

                IsEditMode = false;
                IsNotEditMode = true;
                IsProfileViewVisible = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Error loading employee profile: " + ex.Message, "System Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        [RelayCommand]
        private void GoBack() => IsProfileViewVisible = false;

        [RelayCommand]
        private void EnableEditMode()
        {
            IsEditMode = true;
            IsNotEditMode = false;
        }

        [RelayCommand]
        private void CancelEdit()
        {
            IsEditMode = false;
            IsNotEditMode = true;
            ViewProfile(SelectedEmployee);
        }

        [RelayCommand]
        private async Task SaveChanges()
        {
            try
            {
                EmployeeOperations.Save(SelectedEmployee, SelectedContractType);
                IsEditMode = false; IsNotEditMode = true;
                await LoadData();
                MessageBox.Show("Employee details and contract updated successfully!", "Success");
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Validation / database error"); }
        }

        [RelayCommand]
        private void ConfirmTransfer()
        {
            EditingEmployee = SelectedEmployee;
            ExecuteTransfer();
        }

        private void ExecuteTransfer()
        {
            if (SelectedTargetDept == null || EditingEmployee == null) return;
            try
            {
                EmployeeOperations.Transfer(EditingEmployee.EmployeeID, SelectedTargetDept.DepartmentID);
                IsDialogOpen = false;
                _ = LoadData();
                ViewProfile(EditingEmployee);
                MessageBox.Show("Employee transferred successfully. History and headcounts saved.", "Success");
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Transfer denied"); }
        }

        [RelayCommand]
        private void OpenAddDialog()
        {
            IsTransferMode = false;
            CanEditDepartment = true;
            EditingEmployee = new Employee { Status = "Active", ContractType = "Full-time", StartDate = DateTime.Now.Date };
            FormTitle = "ADD NEW EMPLOYEE";
            IsDialogOpen = true;

            OnPropertyChanged(nameof(IsTransferMode));
            OnPropertyChanged(nameof(CanEditDepartment));
            OnPropertyChanged(nameof(EditingEmployee));
            OnPropertyChanged(nameof(FormTitle));
            OnPropertyChanged(nameof(IsDialogOpen));
        }

        [RelayCommand]
        private void ConfirmAction() => SaveEmployee();

        // ===================================================================
        // ĐỒNG BỘ LƯU HỢP ĐỒNG SANG BẢNG CONTRACTS KHI TẠO MỚI
        // ===================================================================
        private void SaveEmployee()
        {
            try
            {
                EditingEmployee.EmployeeID = EmployeeOperations.Save(EditingEmployee, EditingEmployee.ContractType ?? "Full-time");
                IsDialogOpen = false;
                _ = LoadData();
            }
            catch (DbUpdateException ex) { HandleDatabaseError(ex); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Validation / database error"); }
        }

        private void HandleDatabaseError(DbUpdateException ex)
        {
            // Lấy thông báo lỗi chi tiết nhất từ SQL
            string msg = ex.InnerException?.Message ?? ex.Message;

            // Thay vì tìm chữ UNIQUE KEY, ta tìm trực tiếp tên Index đã đặt
            if (msg.Contains("IX_Employees_Email") || msg.Contains("IX_Employees_Phone"))
            {
                List<string> conflicts = new List<string>();
                if (msg.Contains("IX_Employees_Email")) conflicts.Add("Email");
                if (msg.Contains("IX_Employees_Phone")) conflicts.Add("Phone Number");

                string errorMessage = string.Join(" and ", conflicts) + " already exists in the system.";
                MessageBox.Show(errorMessage, "Duplicate Entry", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            else
            {
                // Nếu không phải lỗi trùng, hiện lỗi gốc để debug
                MessageBox.Show("Database error: " + msg, "System Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        [RelayCommand]
        private void DeleteEmployee(Employee emp)
        {
            if (emp == null) return;
            if (MessageBox.Show($"Mark {emp.FullName} as Resigned? Their record is retained and linked accounts are disabled.",
                "Confirm resignation", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            try { EmployeeOperations.Resign(emp.EmployeeID); _ = LoadData(); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Resignation failed"); }
        }
    }
}
