using System.Diagnostics;
using BloodBankConnect.Web.Models;
using BloodBankConnect.Web.Models.Enums;
using BloodBankConnect.Web.Services.Interfaces;
using BloodBankConnect.Web.ViewModels;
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

    public IActionResult Privacy() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}
