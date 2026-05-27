using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize]
    public class HomeController : Controller
    {
        public IActionResult Index()
        {
            // Redirecionar Administradores e Gestores
            if (User.IsInRole("Admin") || User.IsInRole("Manager"))
            {
                return RedirectToAction("Index", "Admin");
            }

            // Redirecionar Colaboradores
            if (User.IsInRole("Employee"))
            {
                return RedirectToAction("Index", "SelfService");
            }

            // Fallback: Se o utilizador logado não tem Role, envia para um erro ou logout
            return SignOut("Cookies", "oidc");
        }
    }
}