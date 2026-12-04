using System.Security.Claims;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MiniDepartmentEmployeeMvc.Models;
using MiniDepartmentEmployeeMvc.Services;

namespace MiniDepartmentEmployeeMvc.Controllers;

[Authorize]
public class ExcelImportController(ExcelImportService importService, ExcelImportPreviewStore store) : Controller
{
    [HttpGet]
    public IActionResult Index() => View(new ExcelImportPageViewModel());

    [HttpGet]
    public IActionResult Template(string? table)
    {
        if (!ExcelImportService.IsSupportedTable(table)) return BadRequest("Bảng import không hợp lệ.");
        return File(importService.CreateTemplate(table!), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"{table}-template.xlsx");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(ExcelImportService.MaxFileBytes + 65536)]
    public async Task<IActionResult> Preview(string? table, IFormFile? file, CancellationToken cancellationToken)
    {
        var model = new ExcelImportPageViewModel { SelectedTable = table };
        if (!ExcelImportService.IsSupportedTable(table) || file is null)
        {
            model.Error = "Vui lòng chọn bảng nghiệp vụ và file Excel hợp lệ.";
            return View("Index", model);
        }

        var (rows, error) = await importService.PreviewAsync(table!, file, cancellationToken);
        model.Error = error;
        model.Rows = rows;
        if (rows is not null && rows.All(row => row.Errors.Count == 0))
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? throw new InvalidOperationException("The authenticated user has no identifier.");
            var importedRows = rows.Select(row => new ExcelImportRow(row.Name,
                table == "Employees" ? int.Parse(row.DepartmentId, CultureInfo.InvariantCulture) : null)).ToArray();
            model.PreviewToken = store.Add(userId, table!, importedRows);
            if (model.PreviewToken is null) model.Error = "Hệ thống đang có quá nhiều bản xem trước. Vui lòng thử lại sau.";
        }
        return View("Index", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Confirm(string? token, string? mode, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(token) || mode is not ("Append" or "Overwrite"))
            return BadRequest(new { message = "Vui lòng chọn chế độ import hợp lệ." });

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("The authenticated user has no identifier.");
        var preview = store.Take(token, userId);
        if (preview is null)
            return Conflict(new { message = "Bản xem trước đã hết hạn, đã sử dụng hoặc không thuộc tài khoản này. Vui lòng tải lại file." });

        var error = await importService.CommitAsync(preview, mode == "Overwrite", cancellationToken);
        if (error is not null) return Conflict(new { message = error });
        return Json(new { message = $"Đã import {preview.Rows.Count} dòng thành công." });
    }
}
