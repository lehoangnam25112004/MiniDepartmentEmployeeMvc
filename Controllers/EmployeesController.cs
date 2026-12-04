using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniDepartmentEmployeeMvc.Data;
using MiniDepartmentEmployeeMvc.Models;

namespace MiniDepartmentEmployeeMvc.Controllers;

public class EmployeesController(ApplicationDbContext context, ILogger<EmployeesController> logger) : Controller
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
    public async Task<IActionResult> Create()
    {
        var model = new EmployeeFormViewModel();
        await LoadDepartmentsAsync(model);
        return PartialView("_Form", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(EmployeeFormViewModel model)
    {
        await ValidateFormAsync(model);
        if (!ModelState.IsValid)
        {
            return await InvalidFormAsync(model);
        }

        context.Employees.Add(new Employee { Name = model.Name, DepartmentId = model.DepartmentId!.Value });
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateException exception) when (IsForeignKeyViolation(exception))
        {
            logger.LogWarning(exception, "Department {DepartmentId} was unavailable while creating an employee.", model.DepartmentId);
            ModelState.AddModelError(nameof(model.DepartmentId), "Phòng ban không còn tồn tại. Vui lòng chọn phòng ban khác.");
            return await InvalidFormAsync(model);
        }

        return Json(new { message = "Đã tạo nhân viên thành công." });
    }

    [HttpGet]
    public async Task<IActionResult> Details([FromRoute] int id)
    {
        var employee = await context.Employees.AsNoTracking()
            .Include(item => item.Department)
            .SingleOrDefaultAsync(item => item.Id == id);
        return employee is null ? NotFound() : PartialView("_Details", employee);
    }

    [HttpGet]
    public async Task<IActionResult> Edit([FromRoute] int id)
    {
        var employee = await context.Employees.AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id);
        if (employee is null)
        {
            return NotFound();
        }

        var model = new EmployeeFormViewModel
        {
            Id = employee.Id,
            Name = employee.Name,
            DepartmentId = employee.DepartmentId
        };
        await LoadDepartmentsAsync(model);
        return PartialView("_Form", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit([FromRoute] int id, EmployeeFormViewModel model)
    {
        if (id != model.Id)
        {
            return BadRequest(new { message = "Mã nhân viên không hợp lệ." });
        }

        var employee = await context.Employees.FindAsync(id);
        if (employee is null)
        {
            return NotFound(new { message = "Nhân viên không còn tồn tại." });
        }

        await ValidateFormAsync(model);
        if (!ModelState.IsValid)
        {
            return await InvalidFormAsync(model);
        }

        employee.Name = model.Name;
        employee.DepartmentId = model.DepartmentId!.Value;
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "Nhân viên đã thay đổi hoặc không còn tồn tại. Vui lòng tải lại danh sách." });
        }
        catch (DbUpdateException exception) when (IsForeignKeyViolation(exception))
        {
            logger.LogWarning(exception, "Department {DepartmentId} was unavailable while updating employee {EmployeeId}.", model.DepartmentId, id);
            ModelState.AddModelError(nameof(model.DepartmentId), "Phòng ban không còn tồn tại. Vui lòng chọn phòng ban khác.");
            return await InvalidFormAsync(model);
        }

        return Json(new { message = "Đã cập nhật nhân viên thành công." });
    }

    [HttpGet]
    public async Task<IActionResult> Delete([FromRoute] int id)
    {
        var employee = await context.Employees.AsNoTracking()
            .Include(item => item.Department)
            .SingleOrDefaultAsync(item => item.Id == id);
        return employee is null ? NotFound() : PartialView("_Delete", employee);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed([FromRoute] int id)
    {
        var employee = await context.Employees.FindAsync(id);
        if (employee is null)
        {
            return NotFound(new { message = "Nhân viên không còn tồn tại." });
        }

        context.Employees.Remove(employee);
        try
        {
            await context.SaveChangesAsync();
        }
        catch (DbUpdateConcurrencyException)
        {
            return Conflict(new { message = "Nhân viên không còn tồn tại. Vui lòng tải lại danh sách." });
        }

        return Json(new { message = "Đã xóa nhân viên thành công." });
    }

    private async Task<EmployeeListViewModel> GetListAsync(string? search, int page)
    {
        search = search?.Trim() ?? string.Empty;
        IQueryable<Employee> query = context.Employees.AsNoTracking().Include(employee => employee.Department);
        if (search.Length > 0)
        {
            query = query.Where(employee => employee.Name.Contains(search) || employee.Department.Name.Contains(search));
        }

        var count = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(count / (double)PageSize));
        page = Math.Clamp(page, 1, totalPages);
        var employees = await query.OrderBy(employee => employee.Name)
            .ThenBy(employee => employee.Id)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        return new EmployeeListViewModel
        {
            Employees = employees,
            Search = search,
            Page = page,
            TotalPages = totalPages
        };
    }

    private async Task ValidateFormAsync(EmployeeFormViewModel model)
    {
        model.Name = model.Name?.Trim() ?? string.Empty;
        ModelState.Remove(nameof(model.Name));
        TryValidateModel(model);

        if (model.DepartmentId is > 0
            && !await context.Departments.AnyAsync(department => department.Id == model.DepartmentId))
        {
            ModelState.AddModelError(nameof(model.DepartmentId), "Phòng ban không tồn tại. Vui lòng chọn phòng ban hợp lệ.");
        }
    }

    private async Task LoadDepartmentsAsync(EmployeeFormViewModel model)
    {
        model.Departments = await context.Departments.AsNoTracking()
            .OrderBy(department => department.Name)
            .ThenBy(department => department.Id)
            .Select(department => new SelectListItem { Value = department.Id.ToString(), Text = department.Name })
            .ToListAsync();
    }

    private async Task<IActionResult> InvalidFormAsync(EmployeeFormViewModel model)
    {
        await LoadDepartmentsAsync(model);
        Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        return PartialView("_Form", model);
    }

    private static bool IsForeignKeyViolation(DbUpdateException exception)
    {
        return exception.InnerException is SqliteException { SqliteExtendedErrorCode: 787 };
    }
}
