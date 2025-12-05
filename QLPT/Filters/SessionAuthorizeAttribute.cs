using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using QLPT.Utils;
using QLPT.Models;

namespace QLPT.Filters;

public class SessionAuthorizeAttribute : ActionFilterAttribute
{
    public UserRole[]? AllowedRoles { get; set; }

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var session = context.HttpContext.Session;
        if (session.Get<UserSession>("user") == null)
        {
            var req = context.HttpContext.Request;
            var returnUrl = req.Path + req.QueryString;
            context.Result = new RedirectToActionResult("Login", "Auth", new { returnUrl });
            return;
        }

        if (AllowedRoles != null && AllowedRoles.Length > 0)
        {
            var roleStr = session.Get<string>("role");
            if (!Enum.TryParse<UserRole>(roleStr, out var currentRole))
            {
                currentRole = UserRole.Tenant;
            }
            if (!AllowedRoles.Contains(currentRole))
            {
                var req = context.HttpContext.Request;
                var returnUrl = req.Path + req.QueryString;
                context.Result = new RedirectToActionResult("AccessDenied", "Auth", new { returnUrl });
                return;
            }
        }
    }
}


