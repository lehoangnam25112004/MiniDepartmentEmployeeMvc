using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniDepartmentEmployeeMvc.Data;
using MiniDepartmentEmployeeMvc.Models;

namespace MiniDepartmentEmployeeMvc.Controllers;

[Authorize(Roles = "Admin")]
public class UserRolesController(
    UserManager<IdentityUser> users,
    RoleManager<IdentityRole> roles,
    ApplicationDbContext context,
    IConfiguration configuration,
    ILogger<UserRolesController> logger) : Controller
{
    private const int PageSize = 10;

    [HttpGet]
    public async Task<IActionResult> Index(string? search, int page = 1) => View(await GetListAsync(search, page));

    [HttpGet]
    public async Task<IActionResult> List(string? search, int page = 1) => PartialView("_List", await GetListAsync(search, page));

    [HttpGet]
    public async Task<IActionResult> Edit([FromRoute] string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return BadRequest();
        var user = await users.FindByIdAsync(id);
        if (user is null) return NotFound();
        var assignedNames = await users.GetRolesAsync(user);
        var allRoles = await GetRolesAsync();
        var model = new UserRoleFormViewModel
        {
            UserId = user.Id,
            Email = user.Email,
            Roles = allRoles,
            SelectedRoleIds = allRoles.Where(role => role.Name is not null && assignedNames.Contains(role.Name, StringComparer.OrdinalIgnoreCase))
                .Select(role => role.Id).ToList()
        };
        return PartialView("_Form", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit([FromRoute] string? id, UserRoleFormViewModel model)
    {
        if (string.IsNullOrWhiteSpace(id) || id != model.UserId) return BadRequest(new { message = "Mã người dùng không hợp lệ." });
        var user = await users.FindByIdAsync(id);
        if (user is null) return NotFound(new { message = "Người dùng không còn tồn tại." });

        await using var transaction = await context.Database.BeginTransactionAsync();
        var allRoles = await GetRolesAsync();
        var requestedIds = model.SelectedRoleIds.Distinct(StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        if (requestedIds.Any(roleId => allRoles.All(role => role.Id != roleId)))
        {
            ModelState.AddModelError(string.Empty, "Có role không còn tồn tại. Vui lòng chọn lại.");
        }

        var requestedRoles = allRoles.Where(role => requestedIds.Contains(role.Id)).ToList();
        var configuredAdmin = await users.FindByEmailAsync(configuration["DefaultAdmin:Email"] ?? string.Empty);
        if (configuredAdmin?.Id == user.Id && !requestedRoles.Any(role => string.Equals(role.Name, "Admin", StringComparison.OrdinalIgnoreCase)))
        {
            ModelState.AddModelError(string.Empty, "Không thể gỡ role Admin khỏi tài khoản Admin mặc định.");
        }

        if (!ModelState.IsValid)
        {
            model.Email = user.Email;
            model.Roles = allRoles;
            Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
            return PartialView("_Form", model);
        }

        var desiredNames = requestedRoles.Select(role => role.Name ?? throw new InvalidOperationException("Role name is missing.")).ToList();
        var currentNames = await users.GetRolesAsync(user);
        var toAdd = desiredNames.Except(currentNames, StringComparer.OrdinalIgnoreCase).ToArray();
        var toRemove = currentNames.Except(desiredNames, StringComparer.OrdinalIgnoreCase).ToArray();

        if (toRemove.Length > 0 && !Apply(await users.RemoveFromRolesAsync(user, toRemove), user.Id))
            return Conflict(new { message = "Không thể gỡ role. Thay đổi đã được hủy." });
        if (toAdd.Length > 0 && !Apply(await users.AddToRolesAsync(user, toAdd), user.Id))
            return Conflict(new { message = "Không thể gán role. Thay đổi đã được hủy." });
        if ((toAdd.Length > 0 || toRemove.Length > 0) && !Apply(await users.UpdateSecurityStampAsync(user), user.Id))
            return Conflict(new { message = "Không thể cập nhật phiên đăng nhập. Thay đổi đã được hủy." });

        await transaction.CommitAsync();
        return Json(new { message = "Đã cập nhật role người dùng." });
    }

    private async Task<UserRoleListViewModel> GetListAsync(string? search, int page)
    {
        search = search?.Trim() ?? string.Empty;
        var query = users.Users.AsNoTracking();
        if (search.Length > 0)
        {
            query = query.Where(user => (user.Email != null && user.Email.Contains(search))
                || (user.UserName != null && user.UserName.Contains(search)));
        }

        var count = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(count / (double)PageSize));
        page = Math.Clamp(page, 1, totalPages);
        var pageUsers = await query.OrderBy(user => user.Email).ThenBy(user => user.Id)
            .Skip((page - 1) * PageSize).Take(PageSize).ToListAsync();
        var ids = pageUsers.Select(user => user.Id).ToArray();
        var assignments = await (from assignment in context.UserRoles.AsNoTracking()
                                 join role in context.Roles.AsNoTracking() on assignment.RoleId equals role.Id
                                 where ids.Contains(assignment.UserId)
                                 select new { assignment.UserId, role.Name })
            .ToListAsync();
        var rows = pageUsers.Select(user => new UserRoleRowViewModel
        {
            Id = user.Id,
            Email = user.Email,
            UserName = user.UserName,
            Roles = assignments.Where(assignment => assignment.UserId == user.Id)
                .Select(assignment => assignment.Name ?? throw new InvalidOperationException("Role name is missing."))
                .OrderBy(name => name).ToArray()
        }).ToList();
        return new UserRoleListViewModel { Users = rows, Search = search, Page = page, TotalPages = totalPages };
    }

    private Task<List<IdentityRole>> GetRolesAsync() =>
        roles.Roles.AsNoTracking().OrderBy(role => role.Name).ThenBy(role => role.Id).ToListAsync();

    private bool Apply(IdentityResult result, string userId)
    {
        if (!result.Succeeded)
        {
            logger.LogWarning("Could not update roles for user {UserId}: {Errors}", userId, string.Join("; ", result.Errors.Select(error => error.Description)));
        }
        return result.Succeeded;
    }
}
