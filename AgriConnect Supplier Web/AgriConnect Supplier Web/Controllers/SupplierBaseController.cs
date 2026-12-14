using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace AgriConnect.SupplierWeb.Controllers
{
    // Base controller that enforces Supplier session authentication across all portal pages
    public abstract class SupplierBaseController : Controller
    {
        protected int CurrentSupplierId => HttpContext.Session.GetInt32("SupplierId") ?? 0;
        protected string CurrentSupplierName => HttpContext.Session.GetString("SupplierName") ?? "Supplier";
        protected string CurrentSupplierRegion => HttpContext.Session.GetString("SupplierRegion") ?? "Anuradhapura";

        public override void OnActionExecuting(ActionExecutingContext context)
        {
            var token = HttpContext.Session.GetString("JwtToken");
            if (string.IsNullOrEmpty(token))
            {
                context.Result = RedirectToAction("Login", "Account");
                return;
            }

            // Expose Supplier info to the shared navigation layout
            ViewBag.SupplierName = CurrentSupplierName;
            ViewBag.SupplierRegion = CurrentSupplierRegion;
            ViewBag.SupplierId = CurrentSupplierId;

            base.OnActionExecuting(context);
        }

        // Friendly handling when SupplierService is down or rejects the session
        public override void OnActionExecuted(ActionExecutedContext context)
        {
            if (context.Exception is not (HttpRequestException or TaskCanceledException) || context.ExceptionHandled)
                return;

            context.ExceptionHandled = true;
            if (context.Exception is HttpRequestException { StatusCode: System.Net.HttpStatusCode.Unauthorized })
            {
                HttpContext.Session.Clear();
                TempData["Error"] = "Your session is no longer valid. Please sign in again.";
                context.Result = RedirectToAction("Login", "Account");
                return;
            }

            TempData["Error"] = "Could not connect to SupplierService. Make sure it is running, then try again.";
            context.Result = RedirectToAction("Index", "Dashboard");
        }
    }
}