using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace MiniDepartmentEmployeeMvc.Models;

public class RoleFormViewModel
{
    public string? Id { get; set; }

    [Display(Name = "Tên role")]
    [Required(ErrorMessage = "Vui lòng nhập tên role.")]
    [StringLength(256, ErrorMessage = "Tên role không được vượt quá 256 ký tự.")]
    public string Name { get; set; } = string.Empty;
}

public class RoleListViewModel
{
    public required IReadOnlyList<IdentityRole> Roles { get; init; }
    public string Search { get; init; } = string.Empty;
    public int Page { get; init; }
    public int TotalPages { get; init; }
}

public class UserRoleRowViewModel
{
    public required string Id { get; init; }
    public string? Email { get; init; }
    public string? UserName { get; init; }
    public required IReadOnlyList<string> Roles { get; init; }
}

public class UserRoleListViewModel
{
    public required IReadOnlyList<UserRoleRowViewModel> Users { get; init; }
    public string Search { get; init; } = string.Empty;
    public int Page { get; init; }
    public int TotalPages { get; init; }
}

public class UserRoleFormViewModel
{
    [Required]
    public string UserId { get; set; } = string.Empty;

    public List<string> SelectedRoleIds { get; set; } = [];

    [BindNever]
    public string? Email { get; set; }

    [BindNever]
    public List<IdentityRole> Roles { get; set; } = [];
}
