using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MiniDepartmentEmployeeMvc.Data;
using MiniDepartmentEmployeeMvc.Models;

namespace MiniDepartmentEmployeeMvc.Controllers;

[Authorize(Roles = "Admin")]
public class RolesController(
    RoleManager<IdentityRole> roles,
    UserManager<IdentityUser> users,
    ApplicationDbContext context,
    ILogger<RolesController> logger) : Controller
{
    private const int PageSize = 10;

    [HttpGet]
    public async Task<IActionResult> Index(string? search, int page = 1) => View(await GetListAsync(search, page));

    [HttpGet]
    public async Task<IActionResult> List(string? search, int page = 1) => PartialView("_List", await GetListAsync(search, page));

    [HttpGet]
    public IActionResult Create() => PartialView("_Form", new RoleFormViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RoleFormViewModel model)
    {
        NormalizeName(model);
        if (!ModelState.IsValid) return InvalidForm(model);

        var result = await roles.CreateAsync(new IdentityRole(model.Name));
        if (!result.Succeeded)
        {
            AddErrors(result);
            return InvalidForm(model);
        }

        return Json(new { message = "Đã tạo role thành công." });
    }

    [HttpGet]
    public async Task<IActionResult> Details([FromRoute] string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return BadRequest();
        var role = await roles.FindByIdAsync(id);
        return role is null ? NotFound() : PartialView("_Details", role);
    }

    [HttpGet]
    public async Task<IActionResult> Edit([FromRoute] string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return BadRequest();
        var role = await roles.FindByIdAsync(id);
        return role is null ? NotFound() : PartialView("_Form", new RoleFormViewModel { Id = role.Id, Name = role.Name ?? string.Empty });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit([FromRoute] string? id, RoleFormViewModel model)
    {
        if (string.IsNullOrWhiteSpace(id) || id != model.Id) return BadRequest(new { message = "Mã role không hợp lệ." });
        var role = await roles.FindByIdAsync(id);
        if (role is null) return NotFound(new { message = "Role không còn tồn tại." });

        NormalizeName(model);
        if (IsDefaultRole(role.Name) && !string.Equals(role.Name, model.Name, StringComparison.Ordinal))
        {
            ModelState.AddModelError(nameof(model.Name), "Không thể đổi tên role mặc định Admin hoặc User.");
        }
        if (!ModelState.IsValid) return InvalidForm(model);

        if (string.Equals(role.Name, model.Name, StringComparison.Ordinal))
        {
            return Json(new { message = "Role không thay đổi." });
        }

        await using var transaction = await context.Database.BeginTransactionAsync();
        var members = await users.GetUsersInRoleAsync(role.Name!);
        var result = await roles.SetRoleNameAsync(role, model.Name);
        if (!result.Succeeded)
        {
            AddErrors(result);
            return InvalidForm(model);
        }

        result = await roles.UpdateAsync(role);
        if (!result.Succeeded)
        {
            AddErrors(result);
            return InvalidForm(model);
        }

        if (!await InvalidateMembersAsync(members))
        {
            return Conflict(new { message = "Không thể cập nhật phiên đăng nhập. Thay đổi role đã được hủy." });
        }

        await transaction.CommitAsync();
        return Json(new { message = "Đã cập nhật role thành công." });
    }

    [HttpGet]
    public async Task<IActionResult> Delete([FromRoute] string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return BadRequest();
        var role = await roles.FindByIdAsync(id);
        return role is null ? NotFound() : PartialView("_Delete", role);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed([FromRoute] string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return BadRequest(new { message = "Mã role không hợp lệ." });
        var role = await roles.FindByIdAsync(id);
        if (role is null) return NotFound(new { message = "Role không còn tồn tại." });
        if (IsDefaultRole(role.Name))
        {
            return Conflict(new { message = "Không thể xóa role mặc định Admin hoặc User." });
        }

        await using var transaction = await context.Database.BeginTransactionAsync();
        var members = await users.GetUsersInRoleAsync(role.Name!);
        if (!await InvalidateMembersAsync(members))
        {
            return Conflict(new { message = "Không thể cập nhật phiên đăng nhập. Việc xóa đã được hủy." });
        }

        var result = await roles.DeleteAsync(role);
        if (!result.Succeeded)
        {
            logger.LogWarning("Could not delete role {RoleId}: {Errors}", id, string.Join("; ", result.Errors.Select(error => error.Description)));
            return Conflict(new { message = "Không thể xóa role. Vui lòng tải lại và thử lại." });
        }

        await transaction.CommitAsync();
        return Json(new { message = "Đã xóa role thành công." });
    }

    private async Task<RoleListViewModel> GetListAsync(string? search, int page)
    {
        search = search?.Trim() ?? string.Empty;
        var query = roles.Roles.AsNoTracking();
        if (search.Length > 0) query = query.Where(role => role.Name != null && role.Name.Contains(search));
        var count = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(count / (double)PageSize));
        page = Math.Clamp(page, 1, totalPages);
        var items = await query.OrderBy(role => role.Name).ThenBy(role => role.Id)
            .Skip((page - 1) * PageSize).Take(PageSize).ToListAsync();
        return new RoleListViewModel { Roles = items, Search = search, Page = page, TotalPages = totalPages };
    }

    private async Task<bool> InvalidateMembersAsync(IEnumerable<IdentityUser> members)
    {
        foreach (var member in members)
        {
            var result = await users.UpdateSecurityStampAsync(member);
            if (!result.Succeeded)
            {
                logger.LogWarning("Could not update security stamp for user {UserId}: {Errors}", member.Id, string.Join("; ", result.Errors.Select(error => error.Description)));
                return false;
            }
        }
        return true;
    }

    private static bool IsDefaultRole(string? name) =>
        string.Equals(name, "Admin", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "User", StringComparison.OrdinalIgnoreCase);

    private void NormalizeName(RoleFormViewModel model)
    {
        model.Name = model.Name?.Trim() ?? string.Empty;
        ModelState.Remove(nameof(model.Name));
        TryValidateModel(model);
    }

    private IActionResult InvalidForm(RoleFormViewModel model)
    {
        Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        return PartialView("_Form", model);
    }

    private void AddErrors(IdentityResult result)
    {
        foreach (var error in result.Errors) ModelState.AddModelError(string.Empty, error.Description);
    }
}
