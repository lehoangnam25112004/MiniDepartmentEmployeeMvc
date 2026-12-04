namespace MiniDepartmentEmployeeMvc.Models;

public class DepartmentListViewModel
{
    public required IReadOnlyList<Department> Departments { get; init; }
    public string Search { get; init; } = string.Empty;
    public int Page { get; init; }
    public int TotalPages { get; init; }
}
