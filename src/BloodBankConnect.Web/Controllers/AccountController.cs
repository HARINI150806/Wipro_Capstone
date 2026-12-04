using System.Security.Claims;
using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Models.Enums;
using BloodBankConnect.Web.Services.Exceptions;
using BloodBankConnect.Web.Services.Interfaces;
using BloodBankConnect.Web.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;

namespace BloodBankConnect.Web.Controllers;

public class AccountController : Controller
{
    private readonly IAuthService _authService;

    public AccountController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null) =>
        View(new LoginViewModel { ReturnUrl = returnUrl });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _authService.AuthenticateAsync(model.Email, model.Password);
        if (user is null)
        {
            ModelState.AddModelError(string.Empty, "Invalid email or password.");
            return View(model);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserAccountId.ToString()),
            new(ClaimTypes.Name, user.Email),
            new(ClaimTypes.GivenName, user.FullName),
            new(ClaimTypes.Role, user.Role.ToString())
        };

        if (user.Donor is not null)
        {
            claims.Add(new Claim("DonorId", user.Donor.DonorId.ToString()));
        }

        if (user.Hospital is not null)
        {
            claims.Add(new Claim("HospitalId", user.Hospital.HospitalId.ToString()));
        }

        var jwtToken = HttpContext.Session.GetString("JwtToken");
        if (!string.IsNullOrWhiteSpace(jwtToken))
        {
            claims.Add(new Claim("JwtToken", jwtToken));
        }

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity));

        // Store user state in Session
        HttpContext.Session.SetInt32("UserAccountId", user.UserAccountId);
        HttpContext.Session.SetString("UserRole", user.Role.ToString());
        HttpContext.Session.SetString("DisplayName", user.FullName);

        TempData["SuccessMessage"] = $"Signed in as {user.FullName} ({user.Role}).";

        if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return Redirect(model.ReturnUrl);
        }

        return user.Role switch
        {
            UserRole.Admin => RedirectToAction("AdminDashboard", "Home"),
            UserRole.Hospital => RedirectToAction("HospitalDashboard", "Home"),
            UserRole.Donor => RedirectToAction("DonorDashboard", "Home"),
            _ => RedirectToAction("Index", "Home")
        };
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        HttpContext.Session.Clear();
        TempData["SuccessMessage"] = "You have been signed out.";
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult RegisterHospital() => View(new RegisterHospitalViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RegisterHospital(RegisterHospitalViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            var hospital = new Hospital
            {
                Name = model.Name.Trim(),
                LicenseNumber = model.LicenseNumber.Trim(),
                City = model.City.Trim(),
                Address = model.Address.Trim(),
                ContactPhone = model.ContactPhone.Trim()
            };

            await _authService.RegisterHospitalAsync(hospital, model.Email, model.Password);
            TempData["SuccessMessage"] = $"Hospital '{hospital.Name}' registered successfully. You can now sign in.";
            return RedirectToAction(nameof(Login));
        }
        catch (DuplicateEntityException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
        catch (Exception ex)
        {
            ModelState.AddModelError(string.Empty, $"Hospital registration failed: {ex.Message}");
            return View(model);
        }
    }

    [HttpGet]
    public IActionResult AccessDenied() => View();
}
