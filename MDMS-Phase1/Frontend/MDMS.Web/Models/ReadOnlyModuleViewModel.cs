namespace MDMS.Web.Models;

public sealed class ReadOnlyModuleViewModel
{
    public required string Title { get; set; }
    public required string Description { get; set; }
    public required string PrimaryHeading { get; set; }
    public required string SecondaryHeading { get; set; }
    public required string ValueHeading { get; set; }
    public string StatusHeading { get; set; } = "STATUS";
    public IReadOnlyList<ReadOnlyModuleRow> Rows { get; set; } = [];
    public bool ApiUnavailable { get; set; }
}

public sealed record ReadOnlyModuleRow(string Primary, string Secondary, string Value, string Status);
