using StafflyApp.Data.Repositories;

namespace StafflyApp.Services
{
    using StafflyApp.Data;
    using StafflyApp.Models;

    public class EmployeeService
    {
        private readonly EmployeeRepository _repository;

        public EmployeeService()
        {
            _repository = new EmployeeRepository();
        }

        public string? SaveEmployee(Employee emp)
        {
            try { EmployeeOperations.Save(emp, emp.ContractType ?? "Full-time"); return null; }
            catch (Exception ex) { return ex.Message; }
        }
    }
}
