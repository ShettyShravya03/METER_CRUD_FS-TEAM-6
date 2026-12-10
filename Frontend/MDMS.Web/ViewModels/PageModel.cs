namespace MDMS.Web.ViewModels;

public record RowModel(
    int Id,
    Dictionary<string, string> Fields);

public record StatModel(
    string Label,
    string Value,
    IReadOnlyDictionary<string, int>? Breakdown = null);

public record SeriesModel(
    string Label,
    string[] Labels,
    double[] Values);

// Mirror the backend preview response shape for JSON deserialization.
public record ApiPage(
    string Title,
    List<RowModel> Rows,
    List<StatModel> Stats,
    List<SeriesModel> Charts);

// Combine preview data with route state and lookup rows for Razor.
public class PageModel
{
    public string Role { get; set; } = "user";

    public string Feature { get; set; } = "";

    public string Title { get; set; } = "";

    public string? Error { get; set; }

    public ApiPage? Data { get; set; }
    public List<RowModel> Zones { get; set; } = new();

public List<RowModel> Meters { get; set; } = new();

public List<RowModel> Users { get; set; } = new();

public List<RowModel> RelatedUsers { get; set; } = new();

public bool IsDetail { get; set; }

public int? Id { get; set; }
}