namespace MDMS.Application.DTOs;

public record RowDto(
    int Id,
    Dictionary<string, string> Fields);

public record StatDto(
    string Label,
    string Value,
    IReadOnlyDictionary<string, int>? Breakdown = null);

public record SeriesDto(
    string Label,
    string[] Labels,
    double[] Values);

// Combine the table rows, metrics, and chart series for a preview page.
public record PageDto(
    string Title,
    List<RowDto> Rows,
    List<StatDto> Stats,
    List<SeriesDto> Charts);

// Define the optional query filters shared by the preview read endpoints.
public record ReadFilter(
    string Role = "enterprise",
    int? Id = null,
    string? Search = null,
    string? Status = null,
    string? Range = null,
    int? ZoneId = null,
    int? MeterId = null,
    DateTime? From = null,
    DateTime? To = null,
    string? Severity = null,
    string? UserType = null,
    string? AuditUser = null,
    int? Year = null,
    int? AuthenticatedUserId = null,
    int? AuthenticatedZoneId = null);