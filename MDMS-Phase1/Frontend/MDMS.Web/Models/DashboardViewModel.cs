using MDMS.Web.Services;

namespace MDMS.Web.Models;

public sealed class DashboardViewModel
{
    public IReadOnlyList<ZoneSummary> Zones { get; set; } = [];
    public bool ApiUnavailable { get; set; }
}
