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
    }
}