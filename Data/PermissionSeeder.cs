using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MiniDepartmentEmployeeMvc.Models;
using MiniDepartmentEmployeeMvc.Services;

namespace MiniDepartmentEmployeeMvc.Data;

public static class PermissionSeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var admin = await services.GetRequiredService<RoleManager<IdentityRole>>().FindByNameAsync("Admin")
            ?? throw new InvalidOperationException("The Admin role must exist before initializing permissions.");
        var actions = services.GetRequiredService<PermissionCatalog>().GetActions();
        var initialized = await context.PermissionInitializations.AnyAsync(item => item.Id == 1);
        var existing = await context.RolePermissions.Where(permission => permission.RoleId == admin.Id)
            .Select(permission => new { permission.Area, permission.Controller, permission.Action }).ToListAsync();
        context.RolePermissions.AddRange(actions.Where(action => !action.IsPublic && !action.IsAuthenticatedOnly
                && (!initialized || action.IsAdminOnly)
                && !existing.Any(permission => permission.Area == action.Area
                    && permission.Controller == action.Controller && permission.Action == action.Action))
            .Select(action => new RolePermission
            {
                RoleId = admin.Id,
                Area = action.Area,
                Controller = action.Controller,
                Action = action.Action
            }));
        if (!initialized) context.PermissionInitializations.Add(new PermissionInitialization { Id = 1 });
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
    }
}
