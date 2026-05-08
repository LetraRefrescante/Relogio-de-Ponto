using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace WEB_RelogioDePonto.Controllers
{
    // Apenas Admins entram aqui
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        // Se acederes a /Admin, ele mostra a View de entrada do painel
        public IActionResult Index()
        {
            return View();
        }

        /* 
           AVISO: Removi daqui o ListEmployees, EditEmployee e CreateEmployee.
           Essas funções agora moram no EmployeeController para evitar erros 404.
        */
    }
}