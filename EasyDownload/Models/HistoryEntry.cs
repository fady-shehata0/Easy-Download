namespace EasyDownload.Models;

public sealed class HistoryEntry
{
    public DateTime Date { get; set; }
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
    /// <summary>Language-independent status key: "done" or "failed".</summary>
    public string StatusKey { get; set; } = "";
    /// <summary>Localized display status (kept for backward compatibility with older history files).</summary>
    public string Status { get; set; } = "";
    public string Folder { get; set; } = "";
    public string Category { get; set; } = "";
    public string DateText => Date.ToString("yyyy-MM-dd HH:mm");

    public string DisplayStatus
    {
        get
        {
            var l = Services.AppLocalization.Instance;
            return StatusKey switch
            {
                "done" => l["StatusDone"],
                "failed" => string.IsNullOrWhiteSpace(Status) || Status == l["StatusFailed"] || Status.StartsWith(l["StatusFailed"] + ":", StringComparison.Ordinal)
                    ? (string.IsNullOrWhiteSpace(Status) ? l["StatusFailed"] : Status)
                    : l["StatusFailed"],
                _ => Status
            };
        }
    }

    /// <summary>Spoken summary for arrow-key navigation in the history list.</summary>
    public string AccessibleSummary
    {
        get
        {
            var L = Services.AppLocalization.Instance;
            var status = DisplayStatus;
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(DateText)) parts.Add(L["ColDate"] + " " + DateText);
            if (!string.IsNullOrWhiteSpace(Name)) parts.Add(L["ColFile"] + " " + Name);
            if (!string.IsNullOrWhiteSpace(status)) parts.Add(L["ColStatus"] + " " + status);
            if (!string.IsNullOrWhiteSpace(Url)) parts.Add(L["ColUrl"] + " " + Url);
            if (!string.IsNullOrWhiteSpace(Folder)) parts.Add(L["ColFolder"] + " " + Folder);
            return string.Join(" — ", parts);
        }
    }
}
