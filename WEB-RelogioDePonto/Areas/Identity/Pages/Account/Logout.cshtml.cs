// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;
using WEB_RelogioDePonto.Data;   // ✅ Adicionado
using WEB_RelogioDePonto.Models; // ✅ Adicionado

namespace WEB_RelogioDePonto.Areas.Identity.Pages.Account
{
    public class LogoutModel : PageModel
    {
        private readonly SignInManager<IdentityUser> _signInManager;
        private readonly ILogger<LogoutModel> _logger;
        private readonly ApplicationDbContext _context; // ✅ Adicionado

        public LogoutModel(SignInManager<IdentityUser> signInManager,
                           ILogger<LogoutModel> logger,
                           ApplicationDbContext context) // ✅ Injetado no construtor
        {
            _signInManager = signInManager;
            _logger = logger;
            _context = context;
        }

        public async Task<IActionResult> OnPost(string returnUrl = null)
        {
            // 📝 1. Captura o email do utilizador antes de limpar a sessão
            var userEmail = User.Identity?.Name ?? "Anónimo";

            // 📝 2. Cria e grava o log de Logout na tabela de auditoria
            _context.AuditLogs.Add(new AuditLog
            {
                UserId = userEmail,
                Type = "Logout",
                TableName = "Security",
                DateTime = DateTime.UtcNow,
                NewValues = System.Text.Json.JsonSerializer.Serialize(new { Nota = "Utilizador encerrou a sessão voluntariamente." })
            });
            await _context.SaveChangesAsync();

            // 3. Efetua o logout real no sistema
            await _signInManager.SignOutAsync();
            _logger.LogInformation("User logged out.");

            if (returnUrl != null)
            {
                return LocalRedirect(returnUrl);
            }
            else
            {
                // This needs to be a redirect so that the browser performs a new
                // request and the identity for the user gets updated.
                return RedirectToPage();
            }
        }
    }
}