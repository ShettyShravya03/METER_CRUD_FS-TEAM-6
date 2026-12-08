using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;

namespace MDMS.Infrastructure.Reporting;

/// <summary>Draws a <see cref="ReportDocument"/> to an A4 PDF using PDFsharp.</summary>
internal static class PdfReportRenderer
{
    private const double Margin = 40;
    private const double PageW = 595;   // A4 portrait, points
    private const double PageH = 842;
    private const double RowH = 16;
    private const int MaxPdfRows = 2000;

    static PdfReportRenderer()
    {
        if (OperatingSystem.IsWindows())
            GlobalFontSettings.UseWindowsFontsUnderWindows = true;
        else if (GlobalFontSettings.FontResolver == null)
            GlobalFontSettings.FontResolver = new FileFontResolver();
    }

    public static byte[] Render(ReportDocument report)
    {
        using var pdf = new PdfDocument();
        pdf.Info.Title = report.Title;
        pdf.Info.Creator = "MDMS";

        var title = new XFont("Arial", 18, XFontStyleEx.Bold);
        var h2 = new XFont("Arial", 12, XFontStyleEx.Bold);
        var body = new XFont("Arial", 9, XFontStyleEx.Regular);
        var bold = new XFont("Arial", 9, XFontStyleEx.Bold);
        var small = new XFont("Arial", 8, XFontStyleEx.Regular);

        var ink = XBrushes.Black;
        var grey = new XSolidBrush(XColor.FromArgb(90, 100, 115));
        var headFill = new XSolidBrush(XColor.FromArgb(21, 40, 70));
        var zebra = new XSolidBrush(XColor.FromArgb(240, 244, 247));
        var rule = new XPen(XColor.FromArgb(200, 208, 216), 0.5);

        PdfPage page = pdf.AddPage();
        page.Size = PdfSharp.PageSize.A4;
        XGraphics gfx = XGraphics.FromPdfPage(page);
        double y = Margin;
        double contentW = PageW - 2 * Margin;

        void NewPage()
        {
            gfx.Dispose();
            page = pdf.AddPage();
            page.Size = PdfSharp.PageSize.A4;
            gfx = XGraphics.FromPdfPage(page);
            y = Margin;
        }

        void Ensure(double needed)
        {
            if (y + needed > PageH - Margin - 20) NewPage();
        }

        // ---- Title block ----
        gfx.DrawString("MDMS", bold, grey, new XRect(Margin, y, contentW, 12), XStringFormats.TopLeft);
        y += 14;
        gfx.DrawString(report.Title, title, ink, new XRect(Margin, y, contentW, 24), XStringFormats.TopLeft);
        y += 28;

        foreach (var (label, value) in report.Context.Append(("Generated", report.GeneratedAtUtcText)))
        {
            Ensure(RowH);
            gfx.DrawString(label + ":", bold, ink, new XRect(Margin, y, 90, RowH), XStringFormats.TopLeft);
            gfx.DrawString(Fit(gfx, value, body, contentW - 95), body, ink,
                new XRect(Margin + 95, y, contentW - 95, RowH), XStringFormats.TopLeft);
            y += 13;
        }
        y += 4;
        gfx.DrawLine(rule, Margin, y, PageW - Margin, y);
        y += 10;

        // ---- Summary ----
        if (report.Summary.Count > 0)
        {
            Ensure(20 + report.Summary.Count * 14);
            gfx.DrawString("Summary", h2, ink, new XRect(Margin, y, contentW, 16), XStringFormats.TopLeft);
            y += 20;
            foreach (var (label, value) in report.Summary)
            {
                Ensure(14);
                gfx.DrawString(label, body, grey, new XRect(Margin, y, 200, 14), XStringFormats.TopLeft);
                gfx.DrawString(Fit(gfx, value, bold, contentW - 205), bold, ink,
                    new XRect(Margin + 205, y, contentW - 205, 14), XStringFormats.TopLeft);
                y += 14;
            }
            y += 8;
        }

        // ---- Tables ----
        foreach (var table in report.Tables)
        {
            var cols = table.Headers.Length;
            if (cols == 0) continue;

            var rel = table.Widths is { Length: > 0 } w && w.Length == cols
                ? w : Enumerable.Repeat(1.0, cols).ToArray();
            var total = rel.Sum();
            var widths = rel.Select(r => r / total * contentW).ToArray();

            void DrawHeader()
            {
                gfx.DrawRectangle(headFill, Margin, y, contentW, RowH + 2);
                double x = Margin;
                for (int c = 0; c < cols; c++)
                {
                    DrawCell(gfx, table.Headers[c], bold, XBrushes.White, x, y + 2, widths[c], table.RightAligned.Contains(c));
                    x += widths[c];
                }
                y += RowH + 2;
            }

            Ensure(60);
            if (!string.IsNullOrWhiteSpace(table.Heading))
            {
                gfx.DrawString(table.Heading, h2, ink, new XRect(Margin, y, contentW, 16), XStringFormats.TopLeft);
                y += 20;
            }

            DrawHeader();

            if (table.Rows.Count == 0)
            {
                gfx.DrawString("No records for the selected filters.", body, grey,
                    new XRect(Margin + 4, y + 3, contentW, RowH), XStringFormats.TopLeft);
                y += RowH + 4;
            }

            int shown = 0;
            foreach (var row in table.Rows)
            {
                if (shown >= MaxPdfRows) break;

                if (y + RowH > PageH - Margin - 20)
                {
                    NewPage();
                    DrawHeader();
                }

                if (shown % 2 == 1)
                    gfx.DrawRectangle(zebra, Margin, y, contentW, RowH);

                double x = Margin;
                for (int c = 0; c < cols; c++)
                {
                    var text = c < row.Length ? row[c] : "";
                    DrawCell(gfx, text, body, ink, x, y + 2, widths[c], table.RightAligned.Contains(c));
                    x += widths[c];
                }
                y += RowH;
                shown++;
            }

            var note = table.Note;
            if (table.Rows.Count > MaxPdfRows)
                note = $"PDF shows the first {MaxPdfRows} of {table.Rows.Count} rows. Use the CSV export for the full data.";

            if (!string.IsNullOrWhiteSpace(note))
            {
                Ensure(14);
                gfx.DrawString(note, small, grey, new XRect(Margin, y + 3, contentW, 12), XStringFormats.TopLeft);
                y += 16;
            }
            y += 12;
        }

        gfx.Dispose();

        // ---- Footer: timestamp + page numbers on every page ----
        int count = pdf.PageCount;
        for (int i = 0; i < count; i++)
        {
            using var g = XGraphics.FromPdfPage(pdf.Pages[i], XGraphicsPdfPageOptions.Append);
            g.DrawLine(rule, Margin, PageH - Margin, PageW - Margin, PageH - Margin);
            g.DrawString($"MDMS | {report.Title} | Generated {report.GeneratedAtUtcText}", small, grey,
                new XRect(Margin, PageH - Margin + 4, contentW - 60, 12), XStringFormats.TopLeft);
            g.DrawString($"Page {i + 1} of {count}", small, grey,
                new XRect(PageW - Margin - 60, PageH - Margin + 4, 60, 12), XStringFormats.TopRight);
        }

        using var ms = new MemoryStream();
        pdf.Save(ms, false);
        return ms.ToArray();
    }

    private static void DrawCell(XGraphics gfx, string text, XFont font, XBrush brush,
        double x, double y, double width, bool right)
    {
        var fitted = Fit(gfx, text, font, width - 8);
        var rect = new XRect(x + 4, y, width - 8, RowH);
        gfx.DrawString(fitted, font, brush, rect,
            right ? XStringFormats.TopRight : XStringFormats.TopLeft);
    }

    /// <summary>Truncates text with an ellipsis so it fits the given width.</summary>
    private static string Fit(XGraphics gfx, string? text, XFont font, double width)
    {
        text ??= "";
        // PDF text is for reading only; control characters would break layout.
        text = new string(text.Select(ch => char.IsControl(ch) ? ' ' : ch).ToArray());

        if (gfx.MeasureString(text, font).Width <= width) return text;

        const string ellipsis = "...";
        int len = text.Length;
        while (len > 1 && gfx.MeasureString(text[..len] + ellipsis, font).Width > width)
            len--;
        return text[..len] + ellipsis;
    }
}

/// <summary>
/// Fallback font resolver for macOS/Linux dev machines. On Windows PDFsharp uses
/// the installed Arial. Looks for a common sans-serif TTF in standard locations.
/// </summary>
internal sealed class FileFontResolver : IFontResolver
{
    private static readonly string[] Regular =
    [
        "/System/Library/Fonts/Supplemental/Arial.ttf",
        "/Library/Fonts/Arial.ttf",
        "/usr/share/fonts/truetype/liberation/LiberationSans-Regular.ttf",
        "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
    ];

    private static readonly string[] Bold =
    [
        "/System/Library/Fonts/Supplemental/Arial Bold.ttf",
        "/Library/Fonts/Arial Bold.ttf",
        "/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf",
        "/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf",
    ];

    public FontResolverInfo? ResolveTypeface(string familyName, bool isBold, bool isItalic)
        => new FontResolverInfo(isBold ? "mdms-bold" : "mdms-regular");

    public byte[]? GetFont(string faceName)
    {
        var candidates = faceName == "mdms-bold" ? Bold : Regular;
        var path = candidates.FirstOrDefault(File.Exists)
            ?? throw new InvalidOperationException(
                "No usable TrueType font found for PDF generation. Install Arial, Liberation Sans or DejaVu Sans.");
        return File.ReadAllBytes(path);
    }
}
