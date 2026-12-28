using PdfSharp.Drawing;
using PdfSharp.Fonts;
using PdfSharp.Pdf;
using StafflyApp.Models;
using System.IO;

namespace StafflyApp.Services;

public static class AuditPdfService
{
    private sealed class WindowsFontResolver : IFontResolver
    {
        public string DefaultFontName => "Segoe UI";
        public byte[] GetFont(string faceName) => File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Fonts), "segoeui.ttf"));
        public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic) => new("SegoeUI");
    }

    public static void Export(string path, IEnumerable<AuditLog> logs)
    {
        GlobalFontSettings.FontResolver ??= new WindowsFontResolver();
        using var document = new PdfDocument();
        document.Info.Title = "STAFFLY Audit Log";
        var font = new XFont("Segoe UI", 9);
        XGraphics? graphics = null;
        double y = 0;
        void NewPage()
        {
            graphics?.Dispose();
            var page = document.AddPage();
            graphics = XGraphics.FromPdfPage(page); y = 35;
            graphics.DrawString("STAFFLY Audit Log — " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"), font, XBrushes.Black, 30, y); y += 24;
        }
        NewPage();
        foreach (var log in logs)
        {
            var text = $"#{log.LogID} | {log.Timestamp:yyyy-MM-dd HH:mm:ss} | User {log.UserID} | {log.Action} | {log.Detail}";
            var line = "";
            foreach (var word in text.Replace('\r', ' ').Replace('\n', ' ').Split(' '))
            {
                if (graphics!.MeasureString(line + word, font).Width > 525 && line.Length > 0)
                {
                    if (y > 780) NewPage();
                    graphics!.DrawString(line, font, XBrushes.Black, 30, y); y += 13; line = "";
                }
                line += word + " ";
            }
            if (y > 780) NewPage();
            graphics!.DrawString(line, font, XBrushes.Black, 30, y); y += 20;
        }
        graphics?.Dispose(); document.Save(path);
    }
}
