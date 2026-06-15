using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        public IActionResult Index()
        {
            if (User.IsInRole("Admin") || User.IsInRole("Manager"))
            {
                return RedirectToAction("Index", "Admin");
            }

            if (User.IsInRole("Employee"))
            {
                return RedirectToAction("Index", "SelfService");
            }

            return SignOut("Cookies", "oidc");
        }

        [AllowAnonymous]
        public IActionResult Privacy()
        {
            return View();
        }

        /*
         * código de teste, não relacionado com o sistema
        [AllowAnonymous]
        [HttpGet("/EnviarPushTeste")]
        public IActionResult EnviarPushTeste()
        {
            return View();
        }
        */

        /*
        [AllowAnonymous]
        [HttpGet("/WebForm1")]
        public IActionResult WebForm1()
        {
            return View();
        }
        */
    }
}