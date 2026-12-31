namespace EasyDownload.Models;

public sealed class HistoryEntry
{
    public DateTime Date { get; set; }
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
    public string Status { get; set; } = "";
    public string Folder { get; set; } = "";
    public string Category { get; set; } = "";
    public string DateText => Date.ToString("yyyy-MM-dd HH:mm");

    /// <summary>Spoken summary for arrow-key navigation in the history list.</summary>
    public string AccessibleSummary
    {
        get
        {
            var L = Services.AppLocalization.Instance;
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(DateText)) parts.Add(L["ColDate"] + " " + DateText);
            if (!string.IsNullOrWhiteSpace(Name)) parts.Add(L["ColFile"] + " " + Name);
            if (!string.IsNullOrWhiteSpace(Status)) parts.Add(L["ColStatus"] + " " + Status);
            if (!string.IsNullOrWhiteSpace(Url)) parts.Add(L["ColUrl"] + " " + Url);
            if (!string.IsNullOrWhiteSpace(Folder)) parts.Add(L["ColFolder"] + " " + Folder);
            return string.Join(" — ", parts);
        }
    }
}
