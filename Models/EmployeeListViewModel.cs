namespace MiniDepartmentEmployeeMvc.Models;

public class EmployeeListViewModel
{
    public required IReadOnlyList<Employee> Employees { get; init; }
    public string Search { get; init; } = string.Empty;
    public int Page { get; init; }
    public int TotalPages { get; init; }
}
