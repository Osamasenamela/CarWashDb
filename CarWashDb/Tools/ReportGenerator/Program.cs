using System;
using System.IO;
using System.Linq;
using System.Text;

namespace ReportGenerator
{
    class ReportGeneratorTool
    {
        public static void Generate(string[] args)
        {
            string projectRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..")); // Adjust to project root
            string logPath = Path.Combine(projectRoot, "build_errors.log");
            string reportPath = Path.Combine(projectRoot, "Report.md");

            var sb = new StringBuilder();
            sb.AppendLine("# Car Wash Application Report");
            sb.AppendLine();
            sb.AppendLine("## Build Errors");
            sb.AppendLine();
            if (File.Exists(logPath))
            {
                string logContent = File.ReadAllText(logPath);
                sb.AppendLine("```");
                sb.AppendLine(logContent);
                sb.AppendLine("```");
            }
            else
            {
                sb.AppendLine("No build log found.");
            }
            sb.AppendLine();
            sb.AppendLine("## Architecture Overview");
            sb.AppendLine();
            // Controllers
            var controllers = Directory.GetFiles(Path.Combine(projectRoot, "Controllers"), "*Controller.cs", SearchOption.AllDirectories)
                .Select(f => Path.GetFileName(f)).ToList();
            sb.AppendLine("### Controllers");
            if (controllers.Any())
                sb.AppendLine(string.Join("\n", controllers.Select(c => $"- {c}")));
            else
                sb.AppendLine("- None found");
            sb.AppendLine();
            // Models
            var models = Directory.GetFiles(Path.Combine(projectRoot, "Models"), "*.cs", SearchOption.AllDirectories)
                .Select(f => Path.GetFileName(f)).ToList();
            sb.AppendLine("### Models");
            if (models.Any())
                sb.AppendLine(string.Join("\n", models.Select(m => $"- {m}")));
            else
                sb.AppendLine("- None found");
            sb.AppendLine();
            // Views (Razor files)
            var views = Directory.GetFiles(Path.Combine(projectRoot, "Views"), "*.cshtml", SearchOption.AllDirectories)
                .Select(f => Path.GetRelativePath(projectRoot, f)).ToList();
            sb.AppendLine("### Views");
            if (views.Any())
                sb.AppendLine(string.Join("\n", views.Select(v => $"- {v}")));
            else
                sb.AppendLine("- None found");
            sb.AppendLine();
            // Services
            var services = Directory.GetFiles(Path.Combine(projectRoot, "Services"), "*.cs", SearchOption.AllDirectories)
                .Select(f => Path.GetFileName(f)).ToList();
            sb.AppendLine("### Services");
            if (services.Any())
                sb.AppendLine(string.Join("\n", services.Select(s => $"- {s}")));
            else
                sb.AppendLine("- None found");
            sb.AppendLine();

            File.WriteAllText(reportPath, sb.ToString());
            Console.WriteLine($"Report generated at {reportPath}");
        }
    }
}
