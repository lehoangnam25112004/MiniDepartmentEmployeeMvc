using MiniDepartmentEmployeeMvc.Models;

namespace MiniDepartmentEmployeeMvc.Services;

public class ExcelImportPreviewStore
{
    private const int MaxPreviews = 100;
    private readonly Dictionary<string, PendingExcelImport> previews = new();
    private readonly Lock sync = new();

    public string? Add(string userId, string table, IReadOnlyList<ExcelImportRow> rows)
    {
        lock (sync)
        {
            var now = DateTimeOffset.UtcNow;
            foreach (var key in previews.Where(entry => entry.Value.ExpiresAt <= now).Select(entry => entry.Key).ToArray())
                previews.Remove(key);
            if (previews.Count >= MaxPreviews) return null;

            var token = Guid.NewGuid().ToString("N");
            previews.Add(token, new PendingExcelImport(userId, table, rows, now.AddMinutes(15)));
            return token;
        }
    }

    public PendingExcelImport? Take(string token, string userId)
    {
        lock (sync)
        {
            if (!previews.TryGetValue(token, out var preview) || preview.UserId != userId) return null;
            previews.Remove(token);
            return preview.ExpiresAt > DateTimeOffset.UtcNow ? preview : null;
        }
    }
}
