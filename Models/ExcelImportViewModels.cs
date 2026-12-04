namespace MiniDepartmentEmployeeMvc.Models;

public class ExcelImportPageViewModel
{
    public string? SelectedTable { get; set; }
    public string? Error { get; set; }
    public string? PreviewToken { get; set; }
    public IReadOnlyList<ExcelPreviewRow>? Rows { get; set; }
}

public record ExcelPreviewRow(int RowNumber, string Name, string DepartmentId, IReadOnlyList<string> Errors);

public record ExcelImportRow(string Name, int? DepartmentId);

public record PendingExcelImport(string UserId, string Table, IReadOnlyList<ExcelImportRow> Rows, DateTimeOffset ExpiresAt);
