using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PcShop.Data;
using PcShop.Models.Entities;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

namespace PcShop.Controllers;

public class AccountController : Controller
{
    private readonly AppDbContext _db;

    public AccountController(AppDbContext db) => _db = db;

    [HttpGet]
    public IActionResult Register() => View();

    [HttpPost]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        // Проверяем, существует ли email
        if (await _db.Accounts.AnyAsync(c => c.Email == model.Email))
        {
            ModelState.AddModelError("Email", "Пользователь с таким email уже существует");
            return View(model);
        }

        // Создаём пользователя
        var Account = new Account
        {
            Email = model.Email,
            Name = model.Name,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(model.Password),
            Role = "Account",
            CreatedAt = DateTime.UtcNow
        };

        _db.Accounts.Add(Account);
        await _db.SaveChangesAsync();

        // Автоматический вход после регистрации
        await LoginUser(Account);

        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult Login() => View();

    [HttpPost]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var user = await _db.Accounts.FirstOrDefaultAsync(u => u.Email == model.Email);

        if (user != null && BCrypt.Net.BCrypt.Verify(model.Password, user.PasswordHash))
        {
            // 1. Создаем Claims (это правильно и надежно)
            var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Name),
            new Claim(ClaimTypes.Role, user.Role)
        };

            var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var authProperties = new AuthenticationProperties { IsPersistent = true };

            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                new ClaimsPrincipal(claimsIdentity), authProperties);

            // 2. (Опционально) Дублируем в Session для совместимости со старым кодом
            HttpContext.Session.SetInt32("UserId", user.Id);

            return RedirectToAction("Index", "Home");
        }

        ModelState.AddModelError("", "Неверный email или пароль");
        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction("Index", "Home");
    }

    private async Task LoginUser(Account Account)
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, Account.Id.ToString()),
            new Claim(ClaimTypes.Name, Account.Name),
            new Claim(ClaimTypes.Email, Account.Email),
            new Claim(ClaimTypes.Role, Account.Role)
        };

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        var principal = new ClaimsPrincipal(identity);

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties { IsPersistent = true });

        // Сохраняем UserId в сессию для быстрого доступа
        HttpContext.Session.SetInt32("UserId", Account.Id);
    }
}

// ViewModels для аутентификации
public class RegisterViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [Required, MinLength(6)]
    public string Password { get; set; } = string.Empty;

    [Required, Compare("Password")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class LoginViewModel
{
    [Required, EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;
}