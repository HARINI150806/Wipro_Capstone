using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Services.Exceptions;
using BloodBankConnect.Web.Services.Interfaces;
using BloodBankConnect.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace BloodBankConnect.Web.Controllers;

public class CampsController : Controller
{
    private readonly ICampService _campService;
    private readonly IDonorService _donorService;

    public CampsController(ICampService campService, IDonorService donorService)
    {
        _campService = campService;
        _donorService = donorService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int? year)
    {
        ViewBag.FilterYear = year;
        var camps = await _campService.GetCampsAsync(year);
        return View(camps);
    }

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public IActionResult Create() => View(new DonationCamp());

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(DonationCamp model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        await _campService.CreateCampAsync(model);
        TempData["SuccessMessage"] = $"Donation camp '{model.Title}' created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var camp = await _campService.GetCampByIdAsync(id);
        if (camp is null)
        {
            return NotFound();
        }

        var donors = await _donorService.GetAllDonorsAsync();
        var vm = new CampDetailsViewModel
        {
            Camp = camp,
            Donors = donors.Select(d => new SelectListItem
            {
                Value = d.DonorId.ToString(),
                Text = $"{d.FullName} ({d.BloodGroup?.GroupCode} - {d.City})"
            })
        };
        return View(vm);
    }

    [Authorize(Roles = "Admin,Donor")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RegisterDonor(int campId, int selectedDonorId)
    {
        try
        {
            await _campService.RegisterDonorForCampAsync(campId, selectedDonorId);
            TempData["SuccessMessage"] = "Donor registered for donation camp.";
        }
        catch (Exception ex) when (ex is EntityNotFoundException or DonorIneligibleException or DuplicateEntityException or InvalidOperationException)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Details), new { id = campId });
    }
}
