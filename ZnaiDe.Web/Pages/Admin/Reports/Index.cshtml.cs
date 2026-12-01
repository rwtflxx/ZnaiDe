using System.Security.Claims;
using LostFound.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Data.SqlClient;

namespace ZnaiDe.Web.Pages.Admin.Reports;

[Authorize(Roles = "Admin")]
public sealed class IndexModel : PageModel
{
    private readonly ReportsRepository _reports;
    public IndexModel(ReportsRepository reports) => _reports = reports;

    [BindProperty(SupportsGet = true)]
    public DateTime? From { get; set; }

    [BindProperty(SupportsGet = true)]
    public DateTime? To { get; set; }

    public ReportsDashboard Report { get; private set; } = new();
    public string? ErrorMessage { get; private set; }

    public async Task<IActionResult> OnGetAsync()
    {
        if (!int.TryParse(User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out int actorId) || actorId <= 0)
            return Forbid();

        var today = DateTime.UtcNow.Date;
        From ??= new DateTime(today.Year, today.Month, 1).AddMonths(-11);
        To ??= today;

        if (!ModelState.IsValid || !ReportsRules.IsValidPeriod(From.Value, To.Value))
        {
            ErrorMessage = "Перевірте дати: початок не може бути після кінця, максимальний період — 10 років.";
            return Page();
        }

        try
        {
            Report = await _reports.GetAsync(actorId, From.Value, To.Value);
            return Page();
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (SqlException)
        {
            ErrorMessage = "Не вдалося отримати звіти з SQL Server. Перевірте підключення до бази.";
            return Page();
        }
    }
}
