using System.Diagnostics;
using BloodBankConnect.Web.Models;
using BloodBankConnect.Web.Models.Entities;
using BloodBankConnect.Web.Models.Enums;
using BloodBankConnect.Web.Services.Interfaces;
using BloodBankConnect.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BloodBankConnect.Web.Controllers;

public class HomeController : Controller
{
    private readonly IInventoryService _inventoryService;
    private readonly IDonorService _donorService;
    private readonly IRequestService _requestService;
    private readonly ICampService _campService;

    public HomeController(
        IInventoryService inventoryService,
        IDonorService donorService,
        IRequestService requestService,
        ICampService campService)
    {
        _inventoryService = inventoryService;
        _donorService = donorService;
        _requestService = requestService;
        _campService = campService;
    }

    public async Task<IActionResult> Index()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            if (User.IsInRole(nameof(UserRole.Admin))) return RedirectToAction(nameof(AdminDashboard));
            if (User.IsInRole(nameof(UserRole.Hospital))) return RedirectToAction(nameof(HospitalDashboard));
            if (User.IsInRole(nameof(UserRole.Donor))) return RedirectToAction(nameof(DonorDashboard));
        }

        var stockSummaries = await _inventoryService.GetStockSummaryAsync();
        var donors = await _donorService.GetAllDonorsAsync();
        var requests = await _requestService.GetAllRequestsAsync();
        var camps = await _campService.GetCampsAsync();

        var preferredCity = HttpContext.Session.GetString("LastSearchedCity")
            ?? Request.Cookies["PreferredCity"];

        var vm = new DashboardViewModel
        {
            StockSummaries = stockSummaries,
            TotalDonors = donors.Count,
            EligibleDonors = donors.Count(d => _donorService.IsDonorCurrentlyEligible(d)),
            PendingRequests = requests.Count(r => r.Status is RequestStatus.Pending or RequestStatus.PartiallyFulfilled),
            UpcomingCamps = camps.Count(c => c.CampDate.Date >= DateTime.Today && c.Status != CampStatus.Cancelled),
            LastPreferredCity = preferredCity
        };

        return View(vm);
    }

    [Authorize(Roles = nameof(UserRole.Admin))]
    [HttpGet]
    [HttpGet("Admin/Dashboard")]
    public async Task<IActionResult> AdminDashboard()
    {
        var stockSummaries = await _inventoryService.GetStockSummaryAsync();
        var donors = await _donorService.GetAllDonorsAsync();
        var requests = await _requestService.GetAllRequestsAsync();
        var camps = await _campService.GetCampsAsync();

        var openRequests = requests
            .Where(r => r.Status is RequestStatus.Pending or RequestStatus.PartiallyFulfilled)
            .ToList();

        var vm = new AdminDashboardViewModel
        {
            StockSummaries = stockSummaries,
            TotalDonors = donors.Count,
            EligibleDonors = donors.Count(d => _donorService.IsDonorCurrentlyEligible(d)),
            PendingRequests = openRequests.Count,
            UpcomingCamps = camps.Count(c => c.CampDate.Date >= DateTime.Today && c.Status != CampStatus.Cancelled),
            ExpiringSoonUnits = stockSummaries.Sum(s => s.ExpiringSoonUnits),
            OpenRequests = openRequests
        };

        return View(vm);
    }

    [Authorize(Roles = $"{nameof(UserRole.Hospital)},{nameof(UserRole.Admin)}")]
    [HttpGet]
    [HttpGet("Hospital/Dashboard")]
    public async Task<IActionResult> HospitalDashboard()
    {
        var stockSummaries = await _inventoryService.GetStockSummaryAsync();
        var donors = await _donorService.GetAllDonorsAsync();
        var requests = await _requestService.GetAllRequestsAsync();

        int? hospitalId = int.TryParse(User.FindFirst("HospitalId")?.Value, out var hid) ? hid : null;
        var myRequests = hospitalId.HasValue
            ? requests.Where(r => r.HospitalId == hospitalId.Value).ToList()
            : requests.ToList();

        var vm = new HospitalDashboardViewModel
        {
            HospitalId = hospitalId,
            HospitalName = HttpContext.Session.GetString("DisplayName") ?? User.Identity?.Name ?? "Hospital Portal",
            OpenRequestsCount = myRequests.Count(r => r.Status is RequestStatus.Pending or RequestStatus.PartiallyFulfilled),
            FulfilledRequestsCount = myRequests.Count(r => r.Status == RequestStatus.Fulfilled),
            TotalAvailableUnits = stockSummaries.Sum(s => s.AvailableUnits),
            EligibleDonorsCount = donors.Count(d => _donorService.IsDonorCurrentlyEligible(d)),
            MyRequests = myRequests,
            StockSummaries = stockSummaries
        };

        return View(vm);
    }

    [Authorize(Roles = $"{nameof(UserRole.Donor)},{nameof(UserRole.Admin)}")]
    [HttpGet]
    [HttpGet("DonorPortal/Dashboard")]
    public async Task<IActionResult> DonorDashboard()
    {
        var camps = await _campService.GetCampsAsync();
        var upcomingCamps = camps
            .Where(c => c.CampDate.Date >= DateTime.Today && c.Status != CampStatus.Cancelled)
            .ToList();

        Donor? profile = null;
        if (int.TryParse(User.FindFirst("DonorId")?.Value, out var donorId))
        {
            profile = await _donorService.GetDonorByIdAsync(donorId);
        }

        var isEligible = profile is not null && _donorService.IsDonorCurrentlyEligible(profile);
        var cooldownRemaining = 0;
        if (profile?.LastDonationDate is DateTime lastDonation)
        {
            var elapsed = (int)(DateTime.Today - lastDonation.Date).TotalDays;
            cooldownRemaining = Math.Max(0, Donor.CooldownDays - elapsed);
        }

        var vm = new DonorDashboardViewModel
        {
            Profile = profile,
            IsCurrentlyEligible = isEligible,
            CooldownDaysRemaining = cooldownRemaining,
            UpcomingCamps = upcomingCamps
        };

        return View(vm);
    }

    public IActionResult Privacy() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
