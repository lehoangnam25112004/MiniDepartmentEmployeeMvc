using System.Globalization;
using System.IO.Compression;
using System.Xml;
using ClosedXML.Excel;
using DocumentFormat.OpenXml.Packaging;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using MiniDepartmentEmployeeMvc.Data;
using MiniDepartmentEmployeeMvc.Models;

namespace MiniDepartmentEmployeeMvc.Services;

public class ExcelImportService(ApplicationDbContext context, ILogger<ExcelImportService> logger)
{
    public const int MaxFileBytes = 2 * 1024 * 1024;
    private const int MaxRows = 1000;
    private const long MaxExpandedBytes = 20 * 1024 * 1024;
    public static readonly string[] Tables = ["Departments", "Employees"];

    public static bool IsSupportedTable(string? table) => Tables.Contains(table, StringComparer.Ordinal);

    public static string[] Columns(string table) => table switch
    {
        "Departments" => ["Name"],
        "Employees" => ["Name", "DepartmentId"],
        _ => throw new ArgumentException("Unsupported import table.", nameof(table))
    };

    public byte[] CreateTemplate(string table)
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add(table);
        var columns = Columns(table);
        for (var index = 0; index < columns.Length; index++) worksheet.Cell(1, index + 1).Value = columns[index];
        worksheet.Row(1).Style.Font.Bold = true;
        worksheet.Columns().AdjustToContents();
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public async Task<(IReadOnlyList<ExcelPreviewRow>? Rows, string? Error)> PreviewAsync(
        string table, IFormFile file, CancellationToken cancellationToken)
    {
        if (file.Length is <= 0 or > MaxFileBytes || !string.Equals(Path.GetExtension(file.FileName), ".xlsx", StringComparison.OrdinalIgnoreCase))
            return (null, "Vui lòng chọn file .xlsx không rỗng, tối đa 2 MB.");

        using var stream = new MemoryStream();
        await file.CopyToAsync(stream, cancellationToken);
        if (stream.Length > MaxFileBytes) return (null, "File vượt quá 2 MB.");

        try
        {
            stream.Position = 0;
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
            {
                if (archive.Entries.Count > 500 || archive.Entries.Sum(entry => entry.Length) > MaxExpandedBytes)
                    return (null, "Nội dung giải nén của file quá lớn.");
            }
            stream.Position = 0;
            using var workbook = OpenWorkbook(stream);
            if (workbook.Worksheets.Count != 1) return (null, "File phải có đúng một worksheet.");
            var sheet = workbook.Worksheet(1);
            var columns = Columns(table);
            if ((sheet.LastColumnUsed()?.ColumnNumber() ?? 0) != columns.Length
                || columns.Where((column, index) => sheet.Cell(1, index + 1).HasFormula
                    || !string.Equals(sheet.Cell(1, index + 1).GetString().Trim(), column, StringComparison.OrdinalIgnoreCase)).Any())
                return (null, $"Tiêu đề phải theo đúng thứ tự: {string.Join(", ", columns)}.");

            var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;
            if (lastRow > MaxRows + 1) return (null, $"File chỉ được có tối đa {MaxRows} dòng dữ liệu, không tính tiêu đề.");
            var rows = new List<ExcelPreviewRow>();
            for (var rowNumber = 2; rowNumber <= lastRow; rowNumber++)
            {
                var nameCell = sheet.Cell(rowNumber, 1);
                var departmentCell = table == "Employees" ? sheet.Cell(rowNumber, 2) : null;
                if (nameCell.IsEmpty() && (departmentCell is null || departmentCell.IsEmpty())) continue;

                var errors = new List<string>();
                var name = nameCell.HasFormula ? string.Empty : nameCell.GetString().Trim();
                if (nameCell.HasFormula || (!nameCell.IsEmpty() && nameCell.DataType != XLDataType.Text))
                    errors.Add("Name phải là văn bản, không dùng công thức.");
                if (string.IsNullOrWhiteSpace(name)) errors.Add("Name là bắt buộc.");
                else if (name.Length > 100) errors.Add("Name tối đa 100 ký tự.");

                var departmentId = string.Empty;
                if (departmentCell is not null)
                {
                    departmentId = departmentCell.HasFormula ? string.Empty : departmentCell.GetString().Trim();
                    if (departmentCell.HasFormula || !int.TryParse(departmentId, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
                        errors.Add("DepartmentId phải là số nguyên dương, không dùng công thức.");
                }

                rows.Add(new ExcelPreviewRow(rowNumber, Truncate(name), Truncate(departmentId), errors));
            }
            if (rows.Count == 0) return (null, "File không có dòng dữ liệu.");

            if (table == "Employees")
            {
                var ids = rows.Where(row => row.Errors.Count == 0)
                    .Select(row => int.Parse(row.DepartmentId, CultureInfo.InvariantCulture)).Distinct().ToArray();
                var existing = (await context.Departments.AsNoTracking().Where(department => ids.Contains(department.Id))
                    .Select(department => department.Id).ToListAsync(cancellationToken)).ToHashSet();
                rows = rows.Select(row =>
                {
                    if (row.Errors.Count != 0 || existing.Contains(int.Parse(row.DepartmentId, CultureInfo.InvariantCulture))) return row;
                    return row with { Errors = ["DepartmentId không tồn tại."] };
                }).ToList();
            }
            return (rows, null);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or ArgumentException or XmlException or OpenXmlPackageException or OverflowException)
        {
            logger.LogWarning(exception, "Invalid Excel import file.");
            return (null, "Không thể đọc file Excel. Vui lòng kiểm tra định dạng .xlsx.");
        }
    }

    public async Task<string?> CommitAsync(PendingExcelImport import, bool overwrite, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        if (import.Table == "Employees")
        {
            var ids = import.Rows.Select(row => row.DepartmentId!.Value).Distinct().ToArray();
            var existing = await context.Departments.CountAsync(department => ids.Contains(department.Id), cancellationToken);
            if (existing != ids.Length) return "Phòng ban đã thay đổi hoặc không còn tồn tại. Vui lòng tải lại file.";
        }
        else if (overwrite && await context.Employees.AnyAsync(cancellationToken))
        {
            return "Không thể ghi đè phòng ban khi vẫn còn nhân viên tham chiếu. Không có dữ liệu nào được thay đổi.";
        }

        try
        {
            if (import.Table == "Departments")
            {
                if (overwrite) await context.Departments.ExecuteDeleteAsync(cancellationToken);
                context.Departments.AddRange(import.Rows.Select(row => new Department { Name = row.Name }));
            }
            else if (import.Table == "Employees")
            {
                if (overwrite) await context.Employees.ExecuteDeleteAsync(cancellationToken);
                context.Employees.AddRange(import.Rows.Select(row => new Employee { Name = row.Name, DepartmentId = row.DepartmentId!.Value }));
            }
            else
            {
                throw new InvalidOperationException("Unsupported import table.");
            }
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return null;
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            logger.LogWarning(exception, "Import rejected due to a database constraint.");
            return "Dữ liệu hoặc khóa ngoại đã thay đổi. Không có dữ liệu nào được ghi; vui lòng kiểm tra và tải lại file.";
        }
        catch (SqliteException exception) when (exception.SqliteErrorCode == 19)
        {
            logger.LogWarning(exception, "Import rejected due to a database constraint.");
            return "Ràng buộc dữ liệu không cho phép ghi đè. Không có dữ liệu nào được thay đổi.";
        }
    }

    private static string Truncate(string value) => value.Length > 200 ? value[..200] + "…" : value;

    private static XLWorkbook OpenWorkbook(Stream stream)
    {
        try
        {
            return new XLWorkbook(stream);
        }
        catch (NullReferenceException exception)
        {
            // ClosedXML can throw this for a ZIP without a valid workbook part.
            throw new InvalidDataException("The Excel workbook is malformed.", exception);
        }
    }
}
