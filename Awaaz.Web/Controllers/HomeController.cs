using System.Diagnostics;
using Awaaz.Web.Data;
using Awaaz.Web.Models.Enums;
using Awaaz.Web.Models.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Awaaz.Web.Models;
using Awaaz.Web.Services;

namespace Awaaz.Web.Controllers;

public sealed class HomeController(
    ApplicationDbContext dbContext,
    HomeSummary summary) : Controller
{
    public async Task<IActionResult> Index()
    {
        var model = await summary.GetAsync();
        ViewData["Offline"] = model is null;
        return View(model ?? new HomeViewModel());
    }

    [HttpGet]
    public async Task<IActionResult> Search(string? q, CancellationToken token)
    {
        var term = q?.Trim() ?? "";
        ViewData["Query"] = term;
        if (term.Length is < 2 or > 80) return View(Array.Empty<SearchItem>());
        var events = dbContext.PlantationEvents.AsNoTracking()
            .Where(x => x.ApprovalStatus == PlantationEventApprovalStatus.Approved && x.Title.Contains(term))
            .Select(x => new { x.Id, x.Title, Section = "PlantationEvents" });
        var campaigns = dbContext.AwarenessCampaigns.AsNoTracking()
            .Where(x => x.Status == AwarenessCampaignStatus.Published && x.Title.Contains(term))
            .Select(x => new { x.Id, x.Title, Section = "Awareness" });
        return View(await events.Concat(campaigns).OrderBy(x => x.Title).ThenBy(x => x.Id)
            .Take(30).Select(x => new SearchItem(x.Id, x.Title, x.Section)).ToListAsync(token));
    }

    public sealed record SearchItem(Guid Id, string Title, string Section);

    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Status(int code)
    {
        Response.StatusCode = code is >= 400 and <= 599 ? code : 404;
        return View("Error", new ErrorViewModel { RequestId = HttpContext.TraceIdentifier });
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
