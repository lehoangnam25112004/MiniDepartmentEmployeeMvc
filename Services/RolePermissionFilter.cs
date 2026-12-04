using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using MiniDepartmentEmployeeMvc.Data;

namespace MiniDepartmentEmployeeMvc.Services;

public class RolePermissionFilter(ApplicationDbContext db) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var descriptor = (ControllerActionDescriptor)context.ActionDescriptor;
        if (descriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any()) return;

        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            context.Result = new ChallengeResult();
            return;
        }

        if (descriptor.EndpointMetadata.OfType<PermissionExemptAttribute>().Any()) return;

        var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            context.Result = new ForbidResult();
            return;
        }

        var area = descriptor.RouteValues.TryGetValue("area", out var value) ? value ?? string.Empty : string.Empty;
        var allowed = await (from membership in db.UserRoles.AsNoTracking()
                             join permission in db.RolePermissions.AsNoTracking() on membership.RoleId equals permission.RoleId
                             where membership.UserId == userId && permission.Area == area
                                 && permission.Controller == descriptor.ControllerName && permission.Action == descriptor.ActionName
                             select permission.RoleId).AnyAsync(context.HttpContext.RequestAborted);
        if (!allowed) context.Result = new ForbidResult();
    }
}
