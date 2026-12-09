using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace RpgmvpConverterWinForms
{
    /// <summary>Text and JSON summaries of headless runs, including the list of problem lines.</summary>
    internal static class HeadlessReport
    {
        public static string Status(HeadlessRunResult run)
        {
            if (run.Cancelled) return "cancelled";
            if (run.Error != null) return "failed";
            return run.Result.Errors > 0 ? "completed-with-errors" : "ok";
        }

        public static string ToText(HeadlessRunResult run)
        {
            StringBuilder text = new StringBuilder();
            text.AppendLine("Input:     " + run.Input);
            text.AppendLine("Engine:    " + (run.ExtractorId ?? run.Engine.ToString()));
            text.AppendLine("Output:    " + (run.Output ?? "-"));
            text.AppendLine("Status:    " + Status(run));
            if (run.Error != null) text.AppendLine("Error:     " + run.Error);
            text.AppendLine("Extracted: " + run.Result.Extracted + " file(s), " + PathAndFormatUtils.FormatBytes(run.Result.Bytes));
            text.AppendLine("Renamed:   " + run.Result.Renamed + "  Skipped: " + run.Result.Skipped + "  Errors: " + run.Result.Errors);
            text.AppendLine("Time:      " + run.Duration.ToString(@"hh\:mm\:ss"));
            if (run.Problems.Count > 0)
            {
                text.AppendLine("Problems (" + run.Problems.Count + "):");
                foreach (string problem in run.Problems.Take(50)) text.AppendLine("  " + problem);
                if (run.Problems.Count > 50) text.AppendLine("  ... " + (run.Problems.Count - 50) + " more in the JSON report");
            }
            return text.ToString();
        }

        public static Dictionary<string, object> ToDictionary(HeadlessRunResult run)
        {
            Dictionary<string, object> map = new Dictionary<string, object>();
            map["input"] = run.Input;
            map["engine"] = run.ExtractorId ?? run.Engine.ToString();
            map["output"] = run.Output;
            map["status"] = Status(run);
            map["error"] = run.Error;
            map["extracted"] = run.Result.Extracted;
            map["bytes"] = run.Result.Bytes;
            map["renamed"] = run.Result.Renamed;
            map["skipped"] = run.Result.Skipped;
            map["errors"] = run.Result.Errors;
            map["seconds"] = Math.Round(run.Duration.TotalSeconds, 2);
            map["problems"] = run.Problems;
            return map;
        }

        public static string ToJson(IEnumerable<HeadlessRunResult> runs)
        {
            List<object> items = runs.Select(delegate(HeadlessRunResult run) { return (object)ToDictionary(run); }).ToList();
            Dictionary<string, object> root = new Dictionary<string, object>();
            root["runs"] = items;
            root["total"] = items.Count;
            root["failed"] = runs.Count(delegate(HeadlessRunResult run) { return !run.Succeeded; });
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            return serializer.Serialize(root);
        }
    }
}
