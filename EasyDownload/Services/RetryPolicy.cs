using System.IO;
using System.Net;
using System.Net.Http;
using EasyDownload.Models;

namespace EasyDownload.Services;

public enum ResumeAction { StartOver, Append, Completed, Unsupported }

public readonly record struct ResumeDecision(ResumeAction Action, long ExistingBytes);

public static class RetryPolicy
{
    public static bool ShouldRetry(Exception exception, int attempt)
        => attempt < 3 && exception is HttpRequestException or IOException;

    public static ResumeDecision Decide(long existing, HttpStatusCode code, long? contentLength)
    {
        if (existing <= 0) return new ResumeDecision(ResumeAction.StartOver, 0);
        if (code == HttpStatusCode.PartialContent) return new ResumeDecision(ResumeAction.Append, existing);
        if (code == HttpStatusCode.RequestedRangeNotSatisfiable)
        {
            // 416 only proves the file is complete when the server states the same total we hold.
            return contentLength is long total && total > 0 && total == existing
                ? new ResumeDecision(ResumeAction.Completed, existing)
                : new ResumeDecision(ResumeAction.StartOver, 0);
        }
        return new ResumeDecision(ResumeAction.StartOver, 0);
    }
}
