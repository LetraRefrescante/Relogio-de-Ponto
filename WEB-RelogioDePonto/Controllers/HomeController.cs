using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace WEB_RelogioDePonto.Controllers
{
    [Authorize] // Garante que só quem está logado entra
    public class HomeController : Controller
    {
        // O HomeController agora é apenas um router.
        // Não precisa de injeção de dependência do DbContext ou UserManager.

        public IActionResult Index()
        {
            // 1. Redirecionar Administradores e Gestores
            if (User.IsInRole("Admin") || User.IsInRole("Manager"))
            {
                return RedirectToAction("Index", "Admin");
            }

            // 2. Redirecionar Colaboradores (Employee)
            if (User.IsInRole("Employee"))
            {
                return RedirectToAction("Index", "SelfService");
            }

            // 3. Fallback: Se o utilizador logado não tem Role, envia para um erro ou logout
            return SignOut("Cookies", "oidc");
        }
    }
}