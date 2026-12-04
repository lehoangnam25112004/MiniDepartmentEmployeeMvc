using Microsoft.AspNetCore.Identity;
using MiniDepartmentEmployeeMvc.Services;

namespace MiniDepartmentEmployeeMvc.Models;

public class PermissionPageViewModel
{
    public required IReadOnlyList<IdentityRole> Roles { get; init; }
    public required IReadOnlyList<PermissionRowViewModel> Actions { get; init; }
    public required string RoleId { get; init; }
    public string Search { get; init; } = string.Empty;
    public int Page { get; init; }
    public int TotalPages { get; init; }
}

public record PermissionRowViewModel(PermissionAction Action, bool Allowed);

public class PermissionSaveViewModel
{
    public string RoleId { get; set; } = string.Empty;
    public List<PermissionSaveItem> Items { get; set; } = [];
}

public class PermissionSaveItem
{
    public string? Area { get; set; }
    public string Controller { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public bool Allowed { get; set; }
}
