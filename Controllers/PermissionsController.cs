using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniDepartmentEmployeeMvc.Data;
using MiniDepartmentEmployeeMvc.Models;
using MiniDepartmentEmployeeMvc.Services;

namespace MiniDepartmentEmployeeMvc.Controllers;

[Authorize(Roles = "Admin")]
public class PermissionsController(
    ApplicationDbContext context,
    RoleManager<IdentityRole> roles,
    PermissionCatalog catalog) : Controller
{
    private const int PageSize = 10;

    [HttpGet]
    public async Task<IActionResult> Index(string? roleId, string? search, int page = 1)
    {
        var allRoles = await roles.Roles.AsNoTracking().OrderBy(role => role.Name).ToListAsync();
        var selectedRole = string.IsNullOrEmpty(roleId)
            ? allRoles.FirstOrDefault(role => role.NormalizedName == "ADMIN")
            : allRoles.FirstOrDefault(role => role.Id == roleId);
        if (selectedRole is null) return NotFound("Role không tồn tại.");

        search = search?.Trim() ?? string.Empty;
        var actions = catalog.GetActions().Where(action =>
                $"{action.Area} {action.Controller} {action.Action}".Contains(search, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var totalPages = Math.Max(1, (int)Math.Ceiling(actions.Count / (double)PageSize));
        page = Math.Clamp(page, 1, totalPages);
        var grants = await context.RolePermissions.AsNoTracking().Where(permission => permission.RoleId == selectedRole.Id)
            .Select(permission => new { permission.Area, permission.Controller, permission.Action }).ToListAsync();
        var rows = actions.Skip((page - 1) * PageSize).Take(PageSize)
            .Select(action => new PermissionRowViewModel(action, grants.Any(grant =>
                grant.Area == action.Area && grant.Controller == action.Controller && grant.Action == action.Action)))
            .ToList();

        return View(new PermissionPageViewModel
        {
            Roles = allRoles, RoleId = selectedRole.Id, Search = search, Page = page,
            TotalPages = totalPages, Actions = rows
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(PermissionSaveViewModel model)
    {
        if (!ModelState.IsValid || string.IsNullOrEmpty(model.RoleId) || model.Items.Count > PageSize)
            return BadRequest(new { message = "Dữ liệu phân quyền không hợp lệ." });

        var role = await roles.FindByIdAsync(model.RoleId);
        if (role is null) return NotFound(new { message = "Role không còn tồn tại." });

        var catalogActions = catalog.GetActions();
        var keys = new HashSet<(string Area, string Controller, string Action)>();
        foreach (var item in model.Items)
        {
            item.Area ??= string.Empty;
            var key = (item.Area, item.Controller, item.Action);
            var action = catalogActions.FirstOrDefault(entry =>
                entry.Area == item.Area && entry.Controller == item.Controller && entry.Action == item.Action);
            if (!keys.Add(key) || action is null || action.IsPublic || action.IsAuthenticatedOnly || action.IsAdminOnly)
                return BadRequest(new { message = "Danh sách action không hợp lệ hoặc có quyền được bảo vệ." });
        }

        await using var transaction = await context.Database.BeginTransactionAsync();
        var existing = await context.RolePermissions.Where(permission => permission.RoleId == role.Id).ToListAsync();
        foreach (var item in model.Items)
        {
            var grant = existing.FirstOrDefault(permission => permission.Area == item.Area
                && permission.Controller == item.Controller && permission.Action == item.Action);
            if (item.Allowed && grant is null)
                context.RolePermissions.Add(new RolePermission { RoleId = role.Id, Area = item.Area ?? string.Empty, Controller = item.Controller, Action = item.Action });
            else if (!item.Allowed && grant is not null)
                context.RolePermissions.Remove(grant);
        }
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        return Json(new { message = "Đã lưu quyền. Thay đổi có hiệu lực ngay." });
    }
}
