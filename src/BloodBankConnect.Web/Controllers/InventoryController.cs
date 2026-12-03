using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Repositories.Interfaces;
using BloodBankConnect.Web.Services.Exceptions;
using BloodBankConnect.Web.Services.Interfaces;
using BloodBankConnect.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace BloodBankConnect.Web.Controllers;

public class InventoryController : Controller
{
    private readonly IInventoryService _inventoryService;
    private readonly IDonorService _donorService;
    private readonly ICampService _campService;
    private readonly ICsvService _csvService;
    private readonly IRepository<BloodGroup> _bloodGroupRepository;

    public InventoryController(
        IInventoryService inventoryService,
        IDonorService donorService,
        ICampService campService,
        ICsvService csvService,
        IRepository<BloodGroup> bloodGroupRepository)
    {
        _inventoryService = inventoryService;
        _donorService = donorService;
        _campService = campService;
        _csvService = csvService;
        _bloodGroupRepository = bloodGroupRepository;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        ViewBag.StockSummaries = await _inventoryService.GetStockSummaryAsync();
        var units = await _inventoryService.GetAllUnitsAsync();
        return View(units);
    }

    // Attribute Routing using Custom Route Constraint (:bloodgroup)
    [HttpGet("Inventory/Group/{code:bloodgroup}")]
    public async Task<IActionResult> ByBloodGroup(string code)
    {
        var decoded = Uri.UnescapeDataString(code);
        var summary = await _inventoryService.GetStockSummaryByCodeAsync(decoded);
        if (summary is null)
        {
            return NotFound();
        }

        var allUnits = await _inventoryService.GetAllUnitsAsync();
        var filteredUnits = allUnits
            .Where(u => u.BloodGroupId == summary.BloodGroupId)
            .ToList();

        ViewBag.StockSummaries = new[] { summary };
        ViewBag.FilteredGroupCode = summary.GroupCode;
        return View("Index", filteredUnits);
    }

    [Authorize(Roles = "Admin")]
    [HttpGet]
    public async Task<IActionResult> AddUnit()
    {
        var vm = await BuildAddUnitViewModelAsync(new AddBloodUnitViewModel());
        return View(vm);
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddUnit(AddBloodUnitViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(await BuildAddUnitViewModelAsync(model));
        }

        var unit = new BloodUnit
        {
            UnitCode = model.UnitCode,
            BloodGroupId = model.BloodGroupId,
            DonorId = model.DonorId,
            DonationCampId = model.DonationCampId,
            VolumeMl = model.VolumeMl,
            CollectionDate = model.CollectionDate,
            ExpiryDate = model.ExpiryDate
        };

        try
        {
            await _inventoryService.AddBloodUnitAsync(unit);
            TempData["SuccessMessage"] = $"Blood Unit '{unit.UnitCode}' added to inventory.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (ex is ArgumentException or DuplicateEntityException)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(await BuildAddUnitViewModelAsync(model));
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> FlagExpired()
    {
        var count = await _inventoryService.FlagExpiredUnitsAsync();
        TempData["SuccessMessage"] = $"{count} expired blood unit(s) flagged.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> ExportStockCsv()
    {
        var summaries = await _inventoryService.GetStockSummaryAsync();
        var bytes = _csvService.ExportStockSummaryToCsv(summaries);
        return File(bytes, "text/csv", $"blood-stock-summary-{DateTime.Today:yyyyMMdd}.csv");
    }

    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ImportUnitsCsv(IFormFile? csvFile)
    {
        if (csvFile is null || csvFile.Length == 0)
        {
            TempData["ErrorMessage"] = "Please select a non-empty CSV file.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            using var stream = csvFile.OpenReadStream();
            var parsedUnits = await _csvService.ParseBloodUnitsFromCsvAsync(stream);
            var addedCount = 0;

            foreach (var unit in parsedUnits)
            {
                await _inventoryService.AddBloodUnitAsync(unit);
                addedCount++;
            }

            TempData["SuccessMessage"] = $"Successfully imported {addedCount} blood unit(s) from CSV.";
        }
        catch (Exception ex)
        {
            TempData["ErrorMessage"] = $"CSV import failed: {ex.Message}";
        }

        return RedirectToAction(nameof(Index));
    }

    private async Task<AddBloodUnitViewModel> BuildAddUnitViewModelAsync(AddBloodUnitViewModel vm)
    {
        var groups = await _bloodGroupRepository.GetAllAsync();
        var donors = await _donorService.GetAllDonorsAsync();
        var camps = await _campService.GetCampsAsync();

        vm.BloodGroups = groups.OrderBy(g => g.BloodGroupId).Select(g => new SelectListItem
        {
            Value = g.BloodGroupId.ToString(),
            Text = $"{g.GroupCode} ({g.Description})"
        });
        vm.Donors = donors.Select(d => new SelectListItem
        {
            Value = d.DonorId.ToString(),
            Text = $"{d.FullName} ({d.BloodGroup?.GroupCode})"
        });
        vm.Camps = camps.Select(c => new SelectListItem
        {
            Value = c.CampId.ToString(),
            Text = $"{c.Title} - {c.City} ({c.CampDate:yyyy-MM-dd})"
        });
        return vm;
    }
}
