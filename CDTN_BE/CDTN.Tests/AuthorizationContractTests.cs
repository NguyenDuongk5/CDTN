using System.Reflection;
using CDTN.API.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CDTN.Tests;

public sealed class AuthorizationContractTests
{
    [Fact(DisplayName = "AUTHZ-001 Admin controller requires ADMIN role")]
    public void AdminController_requires_admin_role()
    {
        var attribute = typeof(AdminController).GetCustomAttribute<AuthorizeAttribute>();

        Assert.NotNull(attribute);
        Assert.Equal("ADMIN", attribute!.Roles);
    }

    [Fact(DisplayName = "AUTHZ-002 Admin controller exposes only API controller routes")]
    public void AdminController_has_api_controller_and_route_metadata()
    {
        Assert.NotNull(typeof(AdminController).GetCustomAttribute<ApiControllerAttribute>());
        var route = typeof(AdminController).GetCustomAttribute<RouteAttribute>();

        Assert.NotNull(route);
        Assert.Equal("api/admin", route!.Template);
    }

    [Fact(DisplayName = "AUTHZ-003 Admin endpoints do not opt out of authorization")]
    public void Admin_actions_do_not_allow_anonymous_access()
    {
        var actions = typeof(AdminController).GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Where(method => method.DeclaringType == typeof(AdminController));

        Assert.NotEmpty(actions);
        Assert.All(actions, action => Assert.Null(action.GetCustomAttribute<AllowAnonymousAttribute>()));
    }
}
