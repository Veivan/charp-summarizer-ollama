using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OpsDetective.Core.Agents
{
    /// <summary>
    /// Root Cause Analysis Agent - analyzes logs and incidents to identify potential causes
    /// </summary>
    public sealed class RcaAgent
    {
        private readonly RcaConfig _config;

        public RcaAgent(RcaConfig? config = null)
        {
            _config = config ?? new RcaConfig();
        }

        /// <summary>
        /// Analyzes an incident with logs to generate structured analysis data
        /// </summary>
        public RcaResult AnalyzeIncident(IncidentData incident, IEnumerable<LogEntry> logs)
        {
            var relevantLogs = FilterRelevantLogs(logs, incident).ToList();
            var timeline = BuildTimeline(incident, relevantLogs);
            var patterns = ExtractErrorPatterns(relevantLogs);
            var anomalies = DetectAnomalies(relevantLogs);

            return new RcaResult
            {
                IncidentId = incident.Id,
                PotentialCauses = GeneratePotentialCauses(patterns, anomalies),
                Recommendations = GenerateRecommendations(patterns, anomalies),
                Confidence = CalculateConfidence(patterns, anomalies, relevantLogs.Count),
                Timeline = timeline,
                AnalyzedAt = DateTime.UtcNow
            };
        }

        /// <summary>
        /// Analyzes log entries for patterns and anomalies
        /// </summary>
        public LogAnalysis AnalyzeLogs(IEnumerable<LogEntry> logs)
        {
            var logList = logs.ToList();
            var errorPatterns = ExtractErrorPatterns(logList);
            var anomalyCount = CountAnomalies(logList);
            var timeRange = GetTimeRange(logList);

            return new LogAnalysis
            {
                ErrorPatterns = errorPatterns,
                AnomalyCount = anomalyCount,
                TimeRange = timeRange,
                Summary = GenerateLogSummary(logList, errorPatterns, anomalyCount)
            };
        }

        /// <summary>
        /// Generates incident timeline from logs and events
        /// </summary>
        public Timeline BuildTimeline(IncidentData incident, IEnumerable<LogEntry> logs)
        {
            var events = logs
                .Where(log => IsRelevant(log, incident))
                .Select(log => new TimelineEvent
                {
                    Timestamp = log.Timestamp,
                    Source = log.Source,
                    Message = Truncate(log.Message, _config.MaxMessageLength),
                    Severity = MapSeverity(log.Level)
                })
                .OrderBy(e => e.Timestamp)
                .ToList();

            return new Timeline
            {
                IncidentId = incident.Id,
                Events = events,
                Duration = CalculateDuration(events)
            };
        }

        /// <summary>
        /// Exports analysis results to JSON format
        /// </summary>
        public string ExportToJson(RcaResult result)
        {
            return JsonSerializer.Serialize(result, JsonOptions());
        }

        /// <summary>
        /// Imports analysis results from JSON format
        /// </summary>
        public RcaResult? ImportFromJson(string json)
        {
            try
            {
                return JsonSerializer.Deserialize<RcaResult>(json, JsonOptions());
            }
            catch (JsonException)
            {
                return null;
            }
        }

        // Private helper methods
        private IEnumerable<LogEntry> FilterRelevantLogs(IEnumerable<LogEntry> logs, IncidentData incident)
        {
            return logs.Where(log => IsRelevant(log, incident));
        }

        private List<string> ExtractErrorPatterns(IEnumerable<LogEntry> logs)
        {
            var patterns = new HashSet<string>();

            foreach (var log in logs.Where(l => l.Level == "ERROR" || l.Level == "FATAL"))
            {
                // Extract common error patterns
                if (log.Message.Contains("Exception", StringComparison.OrdinalIgnoreCase))
                    patterns.Add("Exception patterns detected");

                if (log.Message.Contains("timeout", StringComparison.OrdinalIgnoreCase))
                    patterns.Add("Timeout issues");

                if (log.Message.Contains("connection", StringComparison.OrdinalIgnoreCase))
                    patterns.Add("Connection problems");

                if (log.Message.Contains("memory", StringComparison.OrdinalIgnoreCase))
                    patterns.Add("Memory-related issues");
            }

            return patterns.ToList();
        }

        private List<LogEntry> DetectAnomalies(IEnumerable<LogEntry> logs)
        {
            var logList = logs.ToList();
            var anomalies = new List<LogEntry>();

            // Detect sudden spikes in error rates
            var errorCounts = logList
                .GroupBy(l => l.Timestamp.ToString("yyyy-MM-dd HH:mm"))
                .Select(g => new { Time = g.Key, Errors = g.Count(l => l.Level == "ERROR") })
                .OrderBy(x => x.Time)
                .ToList();

            if (errorCounts.Any())
            {
                var avgErrors = errorCounts.Average(x => x.Errors);
                var threshold = avgErrors * 3; // 3x average as anomaly threshold

                var anomalyTimes = errorCounts.Where(x => x.Errors > threshold).Select(x => x.Time);
                anomalies.AddRange(logList.Where(l => anomalyTimes.Contains(l.Timestamp.ToString("yyyy-MM-dd HH:mm"))));
            }

            return anomalies;
        }

        private List<string> GeneratePotentialCauses(List<string> patterns, List<LogEntry> anomalies)
        {
            var causes = new List<string>();

            if (patterns.Contains("Exception patterns detected"))
                causes.Add("Application exceptions or unhandled errors");

            if (patterns.Contains("Timeout issues"))
                causes.Add("Network timeouts or slow service responses");

            if (patterns.Contains("Connection problems"))
                causes.Add("Database or external service connectivity issues");

            if (patterns.Contains("Memory-related issues"))
                causes.Add("Memory leaks or insufficient memory allocation");

            if (anomalies.Any())
                causes.Add($"Anomalous activity detected at {anomalies.Count} time periods");

            return causes.Any() ? causes : ["No clear patterns identified"];
        }

        private List<string> GenerateRecommendations(List<string> patterns, List<LogEntry> anomalies)
        {
            var recommendations = new List<string>();

            if (patterns.Contains("Exception patterns detected"))
                recommendations.Add("Review exception handling and add proper error recovery");

            if (patterns.Contains("Timeout issues"))
                recommendations.Add("Increase timeout values or optimize slow operations");

            if (patterns.Contains("Connection problems"))
                recommendations.Add("Check network connectivity and service health");

            if (anomalies.Any())
                recommendations.Add("Investigate system load during anomaly periods");

            recommendations.Add("Monitor system metrics for early warning signs");

            return recommendations;
        }

        private float CalculateConfidence(List<string> patterns, List<LogEntry> anomalies, int logCount)
        {
            if (logCount == 0) return 0.0f;

            float confidence = 0.3f; // Base confidence

            // Increase confidence based on patterns found
            confidence += patterns.Count * 0.15f;

            // Increase confidence based on anomalies
            confidence += Math.Min(anomalies.Count * 0.05f, 0.3f);

            // Increase confidence based on log volume
            confidence += Math.Min(logCount / 100.0f * 0.1f, 0.2f);

            return Math.Min(confidence, 1.0f);
        }

        private string GenerateLogSummary(List<LogEntry> logs, List<string> patterns, int anomalyCount)
        {
            var summary = new StringBuilder();
            summary.AppendLine($"Analyzed {logs.Count} log entries");
            summary.AppendLine($"Found {patterns.Count} error patterns");
            summary.AppendLine($"Detected {anomalyCount} anomalies");

            var timeRange = GetTimeRange(logs);
            summary.AppendLine($"Time range: {timeRange.Start:yyyy-MM-dd HH:mm} to {timeRange.End:yyyy-MM-dd HH:mm}");

            return summary.ToString();
        }

        private bool IsRelevant(LogEntry log, IncidentData incident)
        {
            var timeWindow = TimeSpan.FromHours(_config.TimeWindowHours);
            return Math.Abs((log.Timestamp - incident.OccurredAt).TotalHours) <= timeWindow.TotalHours;
        }

        private int CountAnomalies(IEnumerable<LogEntry> logs)
        {
            return logs.Count(log =>
                log.Level == "ERROR" ||
                log.Level == "FATAL" ||
                log.Message.Contains("exception", StringComparison.OrdinalIgnoreCase));
        }

        private (DateTime Start, DateTime End) GetTimeRange(IEnumerable<LogEntry> logs)
        {
            var timestamps = logs.Select(l => l.Timestamp).ToList();
            return timestamps.Any()
                ? (timestamps.Min(), timestamps.Max())
                : (DateTime.UtcNow, DateTime.UtcNow);
        }

        private TimeSpan CalculateDuration(List<TimelineEvent> events)
        {
            return events.Count > 1
                ? events.Last().Timestamp - events.First().Timestamp
                : TimeSpan.Zero;
        }

        private string Truncate(string text, int maxLength)
        {
            return text.Length <= maxLength ? text : text[..maxLength] + "…";
        }

        private string MapSeverity(string level) => level?.ToUpper() switch
        {
            "ERROR" or "FATAL" => "High",
            "WARN" or "WARNING" => "Medium",
            _ => "Low"
        };

        private JsonSerializerOptions JsonOptions() => new()
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            WriteIndented = true
        };
    }

    // Supporting types
    public record RcaConfig
    {
        public int MaxLogEntries { get; init; } = 100;
        public int MaxMessageLength { get; init; } = 200;
        public int TimeWindowHours { get; init; } = 2;
    }

    public record IncidentData(string Id, string Title, string Description, DateTime OccurredAt)
    {
        public List<string>? Tags { get; init; }
    }

    public record LogEntry(DateTime Timestamp, string Level, string Message, string Source);

    public record RcaResult
    {
        public string IncidentId { get; init; } = "";
        public List<string> PotentialCauses { get; init; } = [];
        public List<string> Recommendations { get; init; } = [];
        public float Confidence { get; init; }
        public Timeline? Timeline { get; init; }
        public DateTime AnalyzedAt { get; init; }
    }

    public record LogAnalysis
    {
        public List<string> ErrorPatterns { get; init; } = [];
        public int AnomalyCount { get; init; }
        public (DateTime Start, DateTime End) TimeRange { get; init; }
        public string Summary { get; init; } = "";
    }

    public record Timeline
    {
        public string IncidentId { get; init; } = "";
        public List<TimelineEvent> Events { get; init; } = [];
        public TimeSpan Duration { get; init; }
    }

    public record TimelineEvent
    {
        public DateTime Timestamp { get; init; }
        public string Source { get; init; } = "";
        public string Message { get; init; } = "";
        public string Severity { get; init; } = "";
    }
}