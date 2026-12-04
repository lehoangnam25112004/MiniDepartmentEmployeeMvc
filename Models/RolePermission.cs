using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.AspNetCore.Identity;

namespace MiniDepartmentEmployeeMvc.Models;

public class RolePermission
{
    [Required]
    public string RoleId { get; set; } = string.Empty;

    [ForeignKey(nameof(RoleId))]
    public IdentityRole Role { get; set; } = null!;

    [Required, StringLength(128)]
    public string Area { get; set; } = string.Empty;

    [Required, StringLength(128)]
    public string Controller { get; set; } = string.Empty;

    [Required, StringLength(128)]
    public string Action { get; set; } = string.Empty;
}

public class PermissionInitialization
{
    public int Id { get; set; }
}
