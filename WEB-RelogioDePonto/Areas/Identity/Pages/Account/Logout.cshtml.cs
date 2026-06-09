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
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.Areas.Identity.Pages.Account
{
    public class LogoutModel : PageModel
    {
        private readonly SignInManager<IdentityUser> _signInManager;
        private readonly ILogger<LogoutModel> _logger;
        private readonly ApplicationDbContext _context;

        public LogoutModel(SignInManager<IdentityUser> signInManager,
                           ILogger<LogoutModel> logger,
                           ApplicationDbContext context)
        {
            _signInManager = signInManager;
            _logger = logger;
            _context = context;
        }

        public async Task<IActionResult> OnPost(string returnUrl = null)
        {
            var userEmail = User.Identity?.Name ?? "Anónimo";

            try
            {
                // Grava a auditoria de segurança
                _context.AuditLogs.Add(new AuditLog
                {
                    UserId = userEmail,
                    Type = "Logout",
                    TableName = "Security",
                    DateTime = DateTime.UtcNow,
                    NewValues = System.Text.Json.JsonSerializer.Serialize(new { Nota = "Utilizador encerrou a sessão voluntariamente." })
                });
                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                // Se falhar a auditoria (ex: problemas com filtros globais no logoff), 
                // regista o erro no log do servidor mas não bloqueia a saída do utilizador
                _logger.LogError(ex, "Erro ao gravar log de auditoria de logout.");
            }

            // Efetua o logout real no sistema de cookies/sessão
            await _signInManager.SignOutAsync();
            _logger.LogInformation("User logged out.");

            if (returnUrl != null)
            {
                return LocalRedirect(returnUrl);
            }
            else
            {
                return RedirectToPage("/Account/Login", new { area = "Identity" });
            }
        }
    }
}