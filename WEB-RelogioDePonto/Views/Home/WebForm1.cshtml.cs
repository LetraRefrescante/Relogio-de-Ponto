using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace WEB_RelogioDePonto.Pages
{
    [AllowAnonymous]
    public class WebForm1Model : PageModel
    {
        public void OnGet()
        {
        }
    }
}