using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Repositories.Interfaces;
using BloodBankConnect.Web.Services.Exceptions;
using BloodBankConnect.Web.Services.Interfaces;
using BloodBankConnect.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace BloodBankConnect.Web.Controllers;

public class RequestsController : Controller
{
    private readonly IRequestService _requestService;
    private readonly IInventoryService _inventoryService;
    private readonly IDonorService _donorService;
    private readonly IRepository<Hospital> _hospitalRepository;
    private readonly IRepository<BloodGroup> _bloodGroupRepository;
    private readonly ILogger<RequestsController> _logger;

    public RequestsController(
        IRequestService requestService,
        IInventoryService inventoryService,
        IDonorService donorService,
        IRepository<Hospital> hospitalRepository,
        IRepository<BloodGroup> bloodGroupRepository,
        ILogger<RequestsController> logger)
    {
        _requestService = requestService;
        _inventoryService = inventoryService;
        _donorService = donorService;
        _hospitalRepository = hospitalRepository;
        _bloodGroupRepository = bloodGroupRepository;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var requests = await _requestService.GetAllRequestsAsync();
        ViewBag.BloodGroups = await GetBloodGroupSelectListAsync();
        return View(requests);
    }

    [Authorize(Roles = "Admin,Hospital")]
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var vm = new CreateRequestViewModel
        {
            Hospitals = await GetHospitalSelectListAsync(),
            BloodGroups = await GetBloodGroupSelectListAsync()
        };
        return View(vm);
    }

    [Authorize(Roles = "Admin,Hospital")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateRequestViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.Hospitals = await GetHospitalSelectListAsync();
            model.BloodGroups = await GetBloodGroupSelectListAsync();
            return View(model);
        }

        // Subscribe to C# UrgentRequestRaised domain event
        var urgentNotified = false;
        void OnUrgentRequest(object? sender, UrgentRequestEventArgs e)
        {
            urgentNotified = true;
            _logger.LogWarning("Event Handler: Urgent alert triggered for Request #{RequestId}.", e.Request.RequestId);
        }

        _requestService.UrgentRequestRaised += OnUrgentRequest;
        try
        {
            var entity = new BloodRequest
            {
                HospitalId = model.HospitalId,
                BloodGroupId = model.BloodGroupId,
                UnitsRequired = model.UnitsRequired,
                UrgencyLevel = model.UrgencyLevel,
                RequiredByDate = model.RequiredByDate,
                Notes = model.Notes
            };

            await _requestService.CreateRequestAsync(entity);
            TempData["SuccessMessage"] = urgentNotified
                ? $"Urgent blood request #{entity.RequestId} created and matching alert event raised."
                : $"Blood request #{entity.RequestId} created.";

            return RedirectToAction(nameof(Index));
        }
        finally
        {
            _requestService.UrgentRequestRaised -= OnUrgentRequest;
        }
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("Requests/Fulfill/{id:int:min(1)}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Fulfill(int id)
    {
        try
        {
            var allocated = await _requestService.FulfillRequestAsync(id);
            TempData["SuccessMessage"] = $"Allocated {allocated} blood unit(s) (FEFO) to Request #{id}.";
        }
        catch (Exception ex) when (ex is InsufficientStockException or EntityNotFoundException or InvalidOperationException)
        {
            TempData["ErrorMessage"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }

    // AJAX JSON endpoint for checking live stock & matching city donors
    [HttpGet]
    public async Task<IActionResult> MatchAvailability(int bloodGroupId, string? city)
    {
        var stockCount = await _inventoryService.GetAvailableCountForGroupAsync(bloodGroupId);
        var donors = await _donorService.FindEligibleDonorsAsync(city, bloodGroupId);

        return Json(new
        {
            bloodGroupId,
            city = city ?? "All",
            availableStockUnits = stockCount,
            eligibleDonorCount = donors.Count,
            donors = donors.Select(d => new
            {
                d.DonorId,
                d.FullName,
                bloodGroup = d.BloodGroup?.GroupCode ?? string.Empty,
                d.City,
                d.Phone
            })
        });
    }

    private async Task<IEnumerable<SelectListItem>> GetHospitalSelectListAsync()
    {
        var hospitals = await _hospitalRepository.GetAllAsync();
        return hospitals.OrderBy(h => h.Name).Select(h => new SelectListItem
        {
            Value = h.HospitalId.ToString(),
            Text = $"{h.Name} ({h.City})"
        });
    }

    private async Task<IEnumerable<SelectListItem>> GetBloodGroupSelectListAsync()
    {
        var groups = await _bloodGroupRepository.GetAllAsync();
        return groups.OrderBy(g => g.BloodGroupId).Select(g => new SelectListItem
        {
            Value = g.BloodGroupId.ToString(),
            Text = $"{g.GroupCode} ({g.Description})"
        });
    }
}
