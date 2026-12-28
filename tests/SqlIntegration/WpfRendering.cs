using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using StafflyApp.ViewModels;
using StafflyApp.Views;

internal static class WpfRendering
{
    public static IReadOnlyList<(string Screen, double Milliseconds)> Run(string output)
    {
        var application = new StafflyApp.App(); application.InitializeComponent();
        var results = new List<(string, double)>();
        void Render(string name, Func<FrameworkElement> create)
        {
            var timer = Stopwatch.StartNew(); var view = create();
            view.Measure(new Size(1250, 700)); view.Arrange(new Rect(0, 0, 1250, 700)); view.UpdateLayout();
            var bitmap = new RenderTargetBitmap(1250, 700, 96, 96, PixelFormats.Pbgra32); bitmap.Render(view); timer.Stop();
            var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bitmap));
            using var stream = File.Create(Path.Combine(output, "rendered-" + name + ".png")); encoder.Save(stream);
            results.Add((name, timer.Elapsed.TotalMilliseconds));
        }
        Render("dashboard", () => new HRDashboardView { DataContext = new HRDashboardViewModel() });
        Render("payroll-approval", () => new PayrollApprovalView { DataContext = new PayrollApprovalViewModel() });
        Render("departments", () => new AdminDeptLimitsView());
        Render("audit", () => new AdminAuditLogsView());
        Render("attendance", () => new AttendanceImportView { DataContext = new AttendanceImportViewModel() });
        return results;
    }
}
