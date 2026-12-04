using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Repositories.Interfaces;
using BloodBankConnect.Web.Services.Exceptions;
using BloodBankConnect.Web.Services.Interfaces;
using BloodBankConnect.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace BloodBankConnect.Web.Controllers;

public class DonorsController : Controller
{
    private readonly IDonorService _donorService;
    private readonly IInventoryService _inventoryService;
    private readonly ICsvService _csvService;
    private readonly IRepository<BloodGroup> _bloodGroupRepository;

    public DonorsController(
        IDonorService donorService,
        IInventoryService inventoryService,
        ICsvService csvService,
        IRepository<BloodGroup> bloodGroupRepository)
    {
        _donorService = donorService;
        _inventoryService = inventoryService;
        _csvService = csvService;
        _bloodGroupRepository = bloodGroupRepository;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? city, int? bloodGroupId)
    {
        if (!string.IsNullOrWhiteSpace(city))
        {
            HttpContext.Session.SetString("LastSearchedCity", city.Trim());
            Response.Cookies.Append("PreferredCity", city.Trim(), new CookieOptions
            {
                Expires = DateTimeOffset.UtcNow.AddDays(7),
                HttpOnly = true,
                IsEssential = true
            });
        }

        var donors = string.IsNullOrWhiteSpace(city) && !bloodGroupId.HasValue
            ? await _donorService.GetAllDonorsAsync()
            : await _donorService.FindEligibleDonorsAsync(city, bloodGroupId);

        ViewBag.BloodGroups = await GetBloodGroupSelectListAsync(bloodGroupId);
        ViewBag.City = city;
        ViewBag.BloodGroupId = bloodGroupId;
        return View(donors);
    }

    // Attribute Routing with min length constraint
    [HttpGet("Donors/City/{city:minlength(2)}")]
    public async Task<IActionResult> ByCity(string city)
    {
        HttpContext.Session.SetString("LastSearchedCity", city.Trim());
        var donors = await _donorService.FindEligibleDonorsAsync(city, null);
        ViewBag.BloodGroups = await GetBloodGroupSelectListAsync(null);
        ViewBag.City = city;
        return View("Index", donors);
    }

    [HttpGet]
    public async Task<IActionResult> Register()
    {
        var vm = new DonorRegistrationViewModel
        {
            BloodGroups = await GetBloodGroupSelectListAsync(null)
        };
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(DonorRegistrationViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.BloodGroups = await GetBloodGroupSelectListAsync(model.BloodGroupId);
            return View(model);
        }

        var donor = new Donor
        {
            FullName = model.FullName,
            Email = model.Email,
            Phone = model.Phone,
            DateOfBirth = model.DateOfBirth,
            LastDonationDate = model.LastDonationDate,
            City = model.City,
            IsEligible = model.IsEligible,
            BloodGroupId = model.BloodGroupId
        };

        try
        {
            await _donorService.RegisterDonorAsync(donor, model.Password);
            TempData["SuccessMessage"] = $"Donor '{donor.FullName}' registered successfully. You can now sign in with your email and password.";
            return User.Identity?.IsAuthenticated == true
                ? RedirectToAction(nameof(Index))
                : RedirectToAction("Login", "Account");
        }
        catch (Exception ex) when (ex is DonorIneligibleException or DuplicateEntityException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            model.BloodGroups = await GetBloodGroupSelectListAsync(model.BloodGroupId);
            return View(model);
        }
    }

    // Remote Validation endpoint
    [AcceptVerbs("GET", "POST")]
    public async Task<IActionResult> IsEmailAvailable(string email, int donorId)
    {
        var available = await _donorService.IsEmailAvailableAsync(email, donorId > 0 ? donorId : null);
        return Json(available);
    }

    // AJAX Partial View endpoint for matching eligible donors + stock
    [HttpGet]
    public async Task<IActionResult> SearchEligibleAjax(string? city, int? bloodGroupId)
    {
        if (!string.IsNullOrWhiteSpace(city))
        {
            HttpContext.Session.SetString("LastSearchedCity", city.Trim());
        }

        var donors = await _donorService.FindEligibleDonorsAsync(city, bloodGroupId);
        var availableUnits = bloodGroupId.HasValue && bloodGroupId.Value > 0
            ? await _inventoryService.GetAvailableCountForGroupAsync(bloodGroupId.Value)
            : 0;

        var vm = new AvailabilityMatchViewModel
        {
            BloodGroupId = bloodGroupId ?? 0,
            City = city,
            AvailableStockUnits = availableUnits,
            EligibleDonors = donors
        };

        return PartialView("_DonorMatchResultsPartial", vm);
    }

    [Authorize(Roles = "Admin,Hospital")]
    [HttpGet]
    public async Task<IActionResult> ExportCsv(string? city, int? bloodGroupId)
    {
        var donors = string.IsNullOrWhiteSpace(city) && !bloodGroupId.HasValue
            ? await _donorService.GetAllDonorsAsync()
            : await _donorService.FindEligibleDonorsAsync(city, bloodGroupId);

        var bytes = _csvService.ExportDonorsToCsv(donors);
        return File(bytes, "text/csv", $"donors-{DateTime.Today:yyyyMMdd}.csv");
    }

    private async Task<IEnumerable<SelectListItem>> GetBloodGroupSelectListAsync(int? selectedId)
    {
        var groups = await _bloodGroupRepository.GetAllAsync();
        return groups.OrderBy(g => g.BloodGroupId).Select(g => new SelectListItem
        {
            Value = g.BloodGroupId.ToString(),
            Text = $"{g.GroupCode} ({g.Description})",
            Selected = selectedId.HasValue && g.BloodGroupId == selectedId.Value
        });
    }
}
