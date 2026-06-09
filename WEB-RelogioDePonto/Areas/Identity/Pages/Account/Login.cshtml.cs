// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using WEB_RelogioDePonto.Data;
using WEB_RelogioDePonto.Models;

namespace WEB_RelogioDePonto.Areas.Identity.Pages.Account
{
    public class LoginModel : PageModel
    {
        private readonly SignInManager<IdentityUser> _signInManager;
        private readonly UserManager<IdentityUser> _userManager;
        private readonly ILogger<LoginModel> _logger;
        private readonly ApplicationDbContext _context;

        public LoginModel(SignInManager<IdentityUser> signInManager,
                          UserManager<IdentityUser> userManager,
                          ILogger<LoginModel> logger,
                          ApplicationDbContext context)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _logger = logger;
            _context = context;
        }

        [BindProperty]
        public InputModel Input { get; set; } = default!;

        public IList<AuthenticationScheme> ExternalLogins { get; set; } = default!;

        public string ReturnUrl { get; set; } = default!;

        [TempData]
        public string ErrorMessage { get; set; } = default!;

        public class InputModel
        {
            [Required]
            [EmailAddress]
            public string Email { get; set; } = string.Empty;

            [Required]
            [DataType(DataType.Password)]
            public string Password { get; set; } = string.Empty;

            [Display(Name = "Remember me?")]
            public bool RememberMe { get; set; }
        }

        public async Task OnGetAsync(string returnUrl)
        {
            if (!string.IsNullOrEmpty(ErrorMessage)) ModelState.AddModelError(string.Empty, ErrorMessage);
            returnUrl ??= Url.Content("~/");
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();
            ReturnUrl = returnUrl;
        }

        public async Task<IActionResult> OnPostAsync(string returnUrl)
        {
            returnUrl ??= Url.Content("~/");
            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

            if (ModelState.IsValid)
            {
                var result = await _signInManager.PasswordSignInAsync(Input.Email, Input.Password, Input.RememberMe, lockoutOnFailure: false);

                // --- SUCESSO NO LOGIN ---
                if (result.Succeeded)
                {
                    _logger.LogInformation("User logged in.");

                    try
                    {
                        // PROTEÇÃO: Auditoria isolada para não travar o login do utilizador
                        _context.AuditLogs.Add(new AuditLog
                        {
                            UserId = Input.Email,
                            Type = "Login_Success",
                            TableName = "Security",
                            DateTime = DateTime.UtcNow,
                            NewValues = System.Text.Json.JsonSerializer.Serialize(new { Nota = "Utilizador iniciou sessão com sucesso." })
                        });
                        await _context.SaveChangesAsync();
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Erro ao gravar log de auditoria de login com sucesso.");
                    }

                    var user = await _userManager.FindByEmailAsync(Input.Email);
                    if (user != null)
                    {
                        if (await _userManager.IsInRoleAsync(user, "Admin") || await _userManager.IsInRoleAsync(user, "Manager"))
                        {
                            return Redirect("/Admin/Index");
                        }

                        if (await _userManager.IsInRoleAsync(user, "Employee"))
                        {
                            return Redirect("/SelfService/Index");
                        }
                    }

                    return LocalRedirect(returnUrl);
                }

                if (result.RequiresTwoFactor) return RedirectToPage("./LoginWith2fa", new { ReturnUrl = returnUrl, RememberMe = Input.RememberMe });

                // --- CONTA BLOQUEADA ---
                if (result.IsLockedOut)
                {
                    try
                    {
                        _context.AuditLogs.Add(new AuditLog
                        {
                            UserId = Input.Email,
                            Type = "Login_LockedOut",
                            TableName = "Security",
                            DateTime = DateTime.UtcNow,
                            OldValues = System.Text.Json.JsonSerializer.Serialize(new { Nota = "Conta temporariamente bloqueada por excesso de tentativas." })
                        });
                        await _context.SaveChangesAsync();
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Erro ao gravar log de auditoria de lockout.");
                    }

                    return RedirectToPage("./Lockout");
                }

                // --- FALHA NAS CREDENCIAIS ---
                try
                {
                    _context.AuditLogs.Add(new AuditLog
                    {
                        UserId = Input.Email,
                        Type = "Login_Failed",
                        TableName = "Security",
                        DateTime = DateTime.UtcNow,
                        OldValues = System.Text.Json.JsonSerializer.Serialize(new { Nota = "Tentativa de login falhada (Credenciais incorretas)." })
                    });
                    await _context.SaveChangesAsync();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Erro ao gravar log de auditoria de login falhado.");
                }

                ModelState.AddModelError(string.Empty, "Invalid login attempt.");
                return Page();
            }
            return Page();
        }
    }
}