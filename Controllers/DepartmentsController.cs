using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniDepartmentEmployeeMvc.Data;
using MiniDepartmentEmployeeMvc.Models;

namespace MiniDepartmentEmployeeMvc.Controllers;

public class DepartmentsController(ApplicationDbContext context, ILogger<DepartmentsController> logger) : Controller
{
    private const int PageSize = 10;

    [HttpGet]
    public async Task<IActionResult> Index(string? search, int page = 1)
    {
        return View(await GetListAsync(search, page));
    }

    [HttpGet]
    public async Task<IActionResult> List(string? search, int page = 1)
    {
        return PartialView("_List", await GetListAsync(search, page));
    }

    [HttpGet]
    public IActionResult Create()
    {
        return PartialView("_Form", new DepartmentFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(DepartmentFormViewModel model)
    {
        NormalizeName(model);
        if (!ModelState.IsValid)
        {
            Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
            return PartialView("_Form", model);
        }

        context.Departments.Add(new Department { Name = model.Name });
        await context.SaveChangesAsync();
        return Json(new { message = "Đã tạo phòng ban thành công." });
    }

    [HttpGet]
    public async Task<IActionResult> Details([FromRoute] int id)
    {
        var department = await context.Departments.AsNoTracking()
            .Include(item => item.Employees)
            .SingleOrDefaultAsync(item => item.Id == id);
        return department is null ? NotFound() : PartialView("_Details", department);
    }

    [HttpGet]
    public async Task<IActionResult> Edit([FromRoute] int id)
    {
        var department = await context.Departments.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id);
        return department is null
            ? NotFound()
            : PartialView("_Form", new DepartmentFormViewModel { Id = department.Id, Name = department.Name });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit([FromRoute] int id, DepartmentFormViewModel model)
    {
        if (id != model.Id)
        {
            return BadRequest(new { message = "Mã phòng ban không hợp lệ." });
        }

        var department = await context.Departments.FindAsync(id);
        if (department is null)
        {
            return NotFound(new { message = "Phòng ban không còn tồn tại." });
        }

        NormalizeName(model);
        if (!ModelState.IsValid)
        {
            Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
            return PartialView("_Form", model);
        }

        department.Name = model.Name;
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "Phòng ban đã thay đổi hoặc không còn tồn tại. Vui lòng tải lại danh sách." });
        }

        return Json(new { message = "Đã cập nhật phòng ban thành công." });
    }

    [HttpGet]
    public async Task<IActionResult> Delete([FromRoute] int id)
    {
        var department = await context.Departments.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id);
        return department is null ? NotFound() : PartialView("_Delete", department);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed([FromRoute] int id)
    {
        var department = await context.Departments.FindAsync(id);
        if (department is null)
        {
            return NotFound(new { message = "Phòng ban không còn tồn tại." });
        }

        if (await context.Employees.AnyAsync(employee => employee.DepartmentId == id))
        {
            return Conflict(new { message = "Không thể xóa phòng ban đang có nhân viên." });
        }

        context.Departments.Remove(department);
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "Phòng ban không còn tồn tại. Vui lòng tải lại danh sách." });
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            if (!await context.Employees.AnyAsync(employee => employee.DepartmentId == id))
            {
                throw;
            }

            logger.LogWarning(exception, "Cannot delete department {DepartmentId} because it has employees.", id);
            return Conflict(new { message = "Không thể xóa phòng ban đang có nhân viên." });
        }

        return Json(new { message = "Đã xóa phòng ban thành công." });
    }

    private async Task<DepartmentListViewModel> GetListAsync(string? search, int page)
    {
        search = search?.Trim() ?? string.Empty;
        var query = context.Departments.AsNoTracking();
        if (search.Length > 0)
        {
            query = query.Where(department => department.Name.Contains(search));
        }

        var count = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(count / (double)PageSize));
        page = Math.Clamp(page, 1, totalPages);
        var departments = await query.OrderBy(department => department.Name)
            .ThenBy(department => department.Id)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        return new DepartmentListViewModel
        {
            Departments = departments,
            Search = search,
            Page = page,
            TotalPages = totalPages
        };
    }

    private void NormalizeName(DepartmentFormViewModel model)
    {
        model.Name = model.Name?.Trim() ?? string.Empty;
        ModelState.Remove(nameof(model.Name));
        TryValidateModel(model);
    }
}
