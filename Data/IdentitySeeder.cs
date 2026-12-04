using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MiniDepartmentEmployeeMvc.Data;

public static class IdentitySeeder
{
    public static async Task SeedAsync(IServiceProvider services)
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        var configuration = services.GetRequiredService<IConfiguration>();
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        var users = services.GetRequiredService<UserManager<IdentityUser>>();
        var email = configuration["DefaultAdmin:Email"];
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new InvalidOperationException("DefaultAdmin:Email must be configured.");
        }

        await using var transaction = await context.Database.BeginTransactionAsync();
        foreach (var role in new[] { "Admin", "User" })
        {
            if (!await roles.RoleExistsAsync(role))
            {
                EnsureSuccess(await roles.CreateAsync(new IdentityRole(role)), $"create role {role}");
            }
        }

        var admin = await users.FindByEmailAsync(email);
        if (admin is null)
        {
            var password = configuration["DefaultAdmin:Password"];
            if (string.IsNullOrWhiteSpace(password))
            {
                throw new InvalidOperationException("Set DefaultAdmin:Password using User Secrets or an environment variable before the first startup.");
            }

            admin = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
            EnsureSuccess(await users.CreateAsync(admin, password), "create the default administrator");
            EnsureSuccess(await users.AddToRoleAsync(admin, "Admin"), "assign the Admin role");
        }
        else if (!admin.EmailConfirmed || !await users.IsInRoleAsync(admin, "Admin"))
        {
            throw new InvalidOperationException("The configured default administrator exists but is not a confirmed Admin. Resolve this manually.");
        }

        await transaction.CommitAsync();
    }

    private static void EnsureSuccess(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException($"Could not {operation}: {string.Join("; ", result.Errors.Select(error => error.Description))}");
        }
    }
}
