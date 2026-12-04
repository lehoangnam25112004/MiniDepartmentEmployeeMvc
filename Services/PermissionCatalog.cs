using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace MiniDepartmentEmployeeMvc.Services;

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class PermissionExemptAttribute : Attribute;

public record PermissionAction(string Area, string Controller, string Action, bool IsPublic, bool IsAuthenticatedOnly, bool IsAdminOnly);

public class PermissionCatalog(IActionDescriptorCollectionProvider provider)
{
    public IReadOnlyList<PermissionAction> GetActions() =>
        provider.ActionDescriptors.Items.OfType<ControllerActionDescriptor>()
            .Select(descriptor =>
            {
                var area = descriptor.RouteValues.TryGetValue("area", out var value) ? value ?? string.Empty : string.Empty;
                var isAdminOnly = area.Length == 0
                    && descriptor.ControllerName is "Roles" or "UserRoles" or "Permissions";
                return new PermissionAction(area, descriptor.ControllerName, descriptor.ActionName,
                    descriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any(),
                    descriptor.EndpointMetadata.OfType<PermissionExemptAttribute>().Any(),
                    isAdminOnly);
            })
            .GroupBy(action => (action.Area, action.Controller, action.Action))
            .Select(group =>
            {
                if (group.Select(action => (action.IsPublic, action.IsAuthenticatedOnly, action.IsAdminOnly)).Distinct().Count() != 1)
                    throw new InvalidOperationException($"Inconsistent authorization metadata for {group.Key}.");
                return group.First();
            })
            .OrderBy(action => action.Area).ThenBy(action => action.Controller).ThenBy(action => action.Action)
            .ToArray();
}
