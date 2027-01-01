using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using EasyDownload.Models;

namespace EasyDownload.Services;

public sealed class DownloadService
{
    private static readonly HttpClient Http = CreateClient();
    private static readonly HttpClient ProbeHttp = CreateProbeClient();
    private readonly AppLocalization L = AppLocalization.Instance;

    public event Action<DownloadJob, string>? Notification;
    public event Action<DownloadJob>? JobChanged;

    private static readonly HashSet<string> MediaHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "youtube.com", "www.youtube.com", "m.youtube.com", "music.youtube.com", "youtu.be", "youtube-nocookie.com",
        "soundcloud.com", "www.soundcloud.com", "m.soundcloud.com", "on.soundcloud.com",
        "vimeo.com", "www.vimeo.com", "dailymotion.com", "www.dailymotion.com",
        "facebook.com", "www.facebook.com", "fb.watch", "instagram.com", "www.instagram.com",
        "tiktok.com", "www.tiktok.com", "twitter.com", "x.com", "twitch.tv", "www.twitch.tv"
    };

    private static HttpClient CreateClient()
    {
        var handler = new HttpClientHandler
        {
            AllowAutoRedirect = true,
            // Keep raw bytes so Content-Length, Range offsets and Content-Range always describe
            // the bytes written to disk (compressed transfers break ranged resume).
            AutomaticDecompression = DecompressionMethods.None
        };
        var h = new HttpClient(handler) { Timeout = TimeSpan.FromHours(6) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
        h.DefaultRequestHeaders.AcceptLanguage.ParseAdd("ar,en;q=0.9");
        return h;
    }

    private static HttpClient CreateProbeClient()
    {
        var client = CreateClient();
        client.Timeout = TimeSpan.FromSeconds(15);
        return client;
    }

    public async Task RunAsync(DownloadJob job)
    {
        job.Cts = new CancellationTokenSource();
        job.PauseRequested = false;
        job.Error = "";
        job.TechnicalError = "";
        job.BytesReceived = 0;
        job.TotalBytes = 0;
        job.Progress = 0;
        job.ProgressText = "0%";
        job.SpeedText = "";
        job.RemainingText = "";
        job.DownloadedText = "";
        var ct = job.Cts.Token;
        try
        {
            if (!Uri.TryCreate(job.Url, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                throw new InvalidOperationException(L["InvalidUrl"]);

            SetState(job, JobState.Resolving, L["StatusResolving"]);
            var ytDlp = Tools.FindYtDlp();
            var useYtDlp = job.IsDirectFile ? false : await ShouldUseYtDlpAsync(uri, ct);

            if (useYtDlp)
            {
                if (ytDlp == null)
                    throw new InvalidOperationException(L["ToolMissing"]);
                await DownloadWithYtDlpAsync(job, ytDlp, ct);
                return;
            }

            await DownloadDirectAsync(job, uri, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            if (job.PauseRequested)
            {
                SetState(job, JobState.Paused, L["StatusPaused"]);
                Notify(job, L.Format("PauseMsgDetail", job.Name));
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(job.FilePath))
                {
                    DeleteWithPartials(job.FilePath, job.OutputFolder);
                    job.FilePath = "";
                }
                job.BytesReceived = 0;
                job.Progress = 0;
                job.ProgressText = "0%";
                job.SpeedText = "";
                job.RemainingText = "";
                SetState(job, JobState.Canceled, L["StatusCanceled"]);
                Notify(job, L.Format("CancelMsgDetail", job.Name));
            }
        }
        catch (OperationCanceledException ex)
        {
            // HttpClient timeout (not user cancellation): treat as a normal failure and keep
            // the partial file so the download can resume later.
            var friendly = ErrorTranslator.Translate("timed out", L);
            job.TechnicalError = ex.Message;
            job.Error = friendly;
            ErrorLogService.Instance.LogError("Download", job.Name, friendly, ex.ToString(), job.Url);
            SetState(job, JobState.Failed, L["StatusFailed"] + ": " + friendly);
            Notify(job, L.Format("FailedMsgDetail", job.Name, friendly));
        }
        catch (Exception ex)
        {
            var raw = ex is EngineException engine ? engine.TechnicalDetails : ex.ToString();
            var rawMessage = ex is EngineException eng ? eng.TechnicalDetails : ex.Message;
            job.TechnicalError = rawMessage;
            var friendly = ErrorTranslator.Translate(rawMessage, L);
            job.Error = friendly;
            ErrorLogService.Instance.LogError("Download", job.Name, friendly, raw, job.Url);
            SetState(job, JobState.Failed, L["StatusFailed"] + ": " + friendly);
            Notify(job, L.Format("FailedMsgDetail", job.Name, friendly));
        }
        finally
        {
            job.Cts?.Dispose();
            job.Cts = null;
        }
    }

    /// <summary>
    /// Verifies and inspects a URL before format selection or download starts.
    /// Determines whether the link is a direct file (archive, image, document, program, etc.),
    /// a supported media item, or a playlist, along with metadata and category.
    /// </summary>
    public async Task<LinkInspectionResult> InspectLinkAsync(string url, string? cookiesBrowser = null, CancellationToken ct = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new InvalidOperationException(L["InvalidUrl"]);

        var host = uri.Host.ToLowerInvariant();
        var isKnownMediaHost = MediaHosts.Contains(host) || host.EndsWith(".youtube.com") || host.EndsWith(".soundcloud.com");

        if (isKnownMediaHost)
            return await InspectMediaAsync(uri, cookiesBrowser, ct);

        if (FileCategorizer.IsKnownDirectExtension(uri))
            return await InspectDirectFileAsync(uri, ct);

        // Unknown extension: probe HTTP headers first (HEAD, then ranged GET fallback).
        var probe = await ProbeHttpAsync(uri, ct);
        var mime = probe.MimeType;
        var isHtml = mime.StartsWith("text/html", StringComparison.OrdinalIgnoreCase);

        if (!isHtml && probe.Succeeded)
            return BuildDirectResult(uri, probe);

        if (isHtml && Tools.FindYtDlp() != null)
        {
            try
            {
                return await InspectMediaAsync(uri, cookiesBrowser, ct);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                // If yt-dlp cannot extract a generic web page, surface a clear error.
                throw new EngineException(ex is EngineException eng ? eng.TechnicalDetails : ex.Message);
            }
        }

        // Fallback: could not confirm HTML or headers failed — return direct result with warning so user can still try.
        if (!probe.Succeeded && !string.IsNullOrWhiteSpace(probe.Error))
        {
            var fallbackName = GetFallbackFileName(uri);
            return new LinkInspectionResult
            {
                Uri = uri,
                Kind = LinkKind.DirectFile,
                DisplayName = fallbackName,
                Extension = Path.GetExtension(fallbackName).ToLowerInvariant(),
                MimeType = "",
                SourceHost = uri.Host,
                FileSizeBytes = null,
                SupportsResume = null,
                Category = FileCategorizer.Categorize(fallbackName, null),
                Warning = probe.Error
            };
        }

        return BuildDirectResult(uri, probe);
    }

    private sealed record HttpProbeInfo(
        bool Succeeded,
        string FileName,
        string MimeType,
        long? ContentLength,
        bool? SupportsResume,
        string? Error);

    private async Task<HttpProbeInfo> ProbeHttpAsync(Uri uri, CancellationToken ct)
    {
        string? lastError = null;
        foreach (var method in new[] { HttpMethod.Head, HttpMethod.Get })
        {
            try
            {
                using var req = new HttpRequestMessage(method, uri);
                if (method == HttpMethod.Get)
                    req.Headers.Range = new RangeHeaderValue(0, 0);

                using var resp = await ProbeHttp.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
                if (!resp.IsSuccessStatusCode && resp.StatusCode != HttpStatusCode.PartialContent)
                {
                    lastError = $"HTTP {(int)resp.StatusCode} ({resp.ReasonPhrase})";
                    // Retry with ranged GET if HEAD is disallowed or fails.
                    if (method == HttpMethod.Head &&
                        resp.StatusCode is HttpStatusCode.MethodNotAllowed or HttpStatusCode.Forbidden or HttpStatusCode.NotImplemented or HttpStatusCode.BadRequest)
                        continue;
                    return new HttpProbeInfo(false, GetFallbackFileName(uri), "", null, null, lastError);
                }

                var mime = resp.Content.Headers.ContentType?.MediaType ?? "";
                long? length = null;
                if (resp.StatusCode == HttpStatusCode.PartialContent && resp.Content.Headers.ContentRange?.Length is long totalLen)
                    length = totalLen;
                else if (resp.Content.Headers.ContentLength is long cl && cl >= 0 && method == HttpMethod.Head)
                    length = cl;
                else if (resp.Content.Headers.ContentLength is long cl2 && cl2 > 1 && method == HttpMethod.Get)
                    length = cl2;

                bool? supportsResume = resp.StatusCode == HttpStatusCode.PartialContent
                    ? true
                    : resp.Headers.AcceptRanges.Any(r => r.Equals("bytes", StringComparison.OrdinalIgnoreCase))
                        ? true
                        : resp.Headers.AcceptRanges.Any(r => r.Equals("none", StringComparison.OrdinalIgnoreCase))
                            ? false
                            : null;

                var fileName = ExtractFileNameFromResponse(uri, resp);
                return new HttpProbeInfo(true, fileName, mime, length, supportsResume, null);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (OperationCanceledException)
            {
                lastError = "timed out";
                if (method == HttpMethod.Head) continue;
            }
            catch (Exception ex)
            {
                lastError = ex.Message;
                if (method == HttpMethod.Head) continue;
            }
        }
        return new HttpProbeInfo(false, GetFallbackFileName(uri), "", null, null, lastError);
    }

    private static readonly string[] WebPageExtensions = [".html", ".htm", ".xhtml", ".shtml"];

    /// <summary>True when the server answered with a web page under a file extension.</summary>
    public static bool LooksLikeWebPage(string? mimeType, string? fileNameOrPath)
    {
        var mime = (mimeType ?? "").Split(';')[0].Trim().ToLowerInvariant();
        if (mime is not ("text/html" or "application/xhtml+xml")) return false;
        var extension = Path.GetExtension(fileNameOrPath ?? "").ToLowerInvariant();
        return !WebPageExtensions.Contains(extension);
    }

    private async Task<LinkInspectionResult> InspectDirectFileAsync(Uri uri, CancellationToken ct)
    {
        var probe = await ProbeHttpAsync(uri, ct);
        if (probe.Succeeded && LooksLikeWebPage(probe.MimeType, probe.FileName))
            throw new EngineException("web page returned instead of a file");
        return BuildDirectResult(uri, probe);
    }

    private static LinkInspectionResult BuildDirectResult(Uri uri, HttpProbeInfo probe)
    {
        var name = string.IsNullOrWhiteSpace(probe.FileName) ? GetFallbackFileName(uri) : probe.FileName;
        var ext = Path.GetExtension(name).ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(ext))
            ext = FileNaming.ExtensionFromMime(probe.MimeType) ?? "";
        var category = FileCategorizer.Categorize(name, probe.MimeType);
        return new LinkInspectionResult
        {
            Uri = uri,
            Kind = LinkKind.DirectFile,
            DisplayName = name,
            Extension = ext,
            MimeType = probe.MimeType,
            SourceHost = uri.Host,
            FileSizeBytes = probe.ContentLength,
            SupportsResume = probe.SupportsResume,
            Category = category,
            Warning = probe.Succeeded ? null : probe.Error
        };
    }

    private async Task<LinkInspectionResult> InspectMediaAsync(Uri uri, string? cookiesBrowser, CancellationToken ct)
    {
        var ytDlp = Tools.FindYtDlp();
        if (ytDlp == null)
            throw new InvalidOperationException(L["ToolMissing"]);

        var startInfo = new ProcessStartInfo
        {
            FileName = ytDlp,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        startInfo.Environment["PYTHONIOENCODING"] = "utf-8";
        var args = new List<string>
        {
            "--ignore-config", "--no-warnings", "--flat-playlist", "--dump-single-json", "--skip-download"
        };
        if (!string.IsNullOrWhiteSpace(cookiesBrowser) && !cookiesBrowser.Equals("none", StringComparison.OrdinalIgnoreCase))
            args.AddRange(["--cookies-from-browser", cookiesBrowser]);
        args.AddRange(["--", uri.AbsoluteUri]);
        foreach (var arg in args) startInfo.ArgumentList.Add(arg);

        using var process = new Process { StartInfo = startInfo };
        process.Start();
        var outputTask = process.StandardOutput.ReadToEndAsync(ct);
        var errorTask = process.StandardError.ReadToEndAsync(ct);
        using var reg = ct.Register(() => { try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { } });
        await process.WaitForExitAsync(ct);
        var output = await outputTask;
        var error = await errorTask;

        if (process.ExitCode != 0 || string.IsNullOrWhiteSpace(output))
        {
            var detail = string.IsNullOrWhiteSpace(error) ? L["ExtractError"] : error.Trim();
            throw new EngineException(detail);
        }

        var metadata = ParsePlaylistMetadata(output);
        if (metadata != null && metadata.IsPlaylist && metadata.VideoCount > 1)
        {
            if (metadata.KnownDurationCount < Math.Ceiling(metadata.VideoCount / 2.0))
                await FillMissingDurationsAsync(ytDlp, uri.AbsoluteUri, metadata, ct).ConfigureAwait(false);
            return new LinkInspectionResult
            {
                Uri = uri,
                Kind = LinkKind.Playlist,
                DisplayName = string.IsNullOrWhiteSpace(metadata.Name) ? uri.Host : metadata.Name,
                SourceHost = uri.Host,
                Category = FileCategory.Video,
                Playlist = metadata,
                SupportsResume = true
            };
        }

        var inspection = ParseMediaInspection(uri, output);
        return inspection;
    }

    public static LinkInspectionResult ParseMediaInspection(Uri uri, string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var title = root.TryGetProperty("title", out var t) ? t.GetString() : null;
            var ext = root.TryGetProperty("ext", out var e) ? e.GetString() : null;
            double? duration = root.TryGetProperty("duration", out var d) && d.ValueKind == JsonValueKind.Number && d.TryGetDouble(out var sec) ? sec : null;
            long? size = null;
            if (root.TryGetProperty("filesize", out var fs) && fs.ValueKind == JsonValueKind.Number && fs.TryGetInt64(out var s1))
                size = s1;
            else if (root.TryGetProperty("filesize_approx", out var fa) && fa.ValueKind == JsonValueKind.Number && fa.TryGetInt64(out var s2))
                size = s2;

            var heights = new HashSet<int>();
            var hasVideo = false;
            var hasAudio = false;
            if (root.TryGetProperty("formats", out var formats) && formats.ValueKind == JsonValueKind.Array)
            {
                foreach (var fmt in formats.EnumerateArray())
                {
                    var vcodec = fmt.TryGetProperty("vcodec", out var vc) ? vc.GetString() : null;
                    var acodec = fmt.TryGetProperty("acodec", out var ac) ? ac.GetString() : null;
                    if (!string.IsNullOrWhiteSpace(vcodec) && vcodec != "none") hasVideo = true;
                    if (!string.IsNullOrWhiteSpace(acodec) && acodec != "none") hasAudio = true;
                    if (fmt.TryGetProperty("height", out var h) && h.ValueKind == JsonValueKind.Number && h.TryGetInt32(out var hv) && hv > 0)
                        heights.Add(hv);
                }
            }

            var category = !hasVideo && hasAudio
                ? FileCategory.Audio
                : uri.Host.Contains("soundcloud", StringComparison.OrdinalIgnoreCase)
                    ? FileCategory.Audio
                    : FileCategory.Video;

            return new LinkInspectionResult
            {
                Uri = uri,
                Kind = LinkKind.Media,
                DisplayName = string.IsNullOrWhiteSpace(title) ? uri.Host : title,
                Extension = string.IsNullOrWhiteSpace(ext) ? "" : "." + ext.TrimStart('.'),
                SourceHost = uri.Host,
                FileSizeBytes = size,
                DurationSeconds = duration,
                SupportsResume = true,
                Category = category,
                AvailableVideoHeights = heights.OrderByDescending(x => x).ToList()
            };
        }
        catch
        {
            return new LinkInspectionResult
            {
                Uri = uri,
                Kind = LinkKind.Media,
                DisplayName = uri.Host,
                SourceHost = uri.Host,
                SupportsResume = true,
                Category = FileCategory.Video
            };
        }
    }

    private static string GetFallbackFileName(Uri uri)
    {
        var fallback = Uri.UnescapeDataString(Path.GetFileName(uri.LocalPath));
        fallback = FileNaming.Sanitize(fallback);
        return string.IsNullOrWhiteSpace(fallback) ? "download" : fallback;
    }

    private static string ExtractFileNameFromResponse(Uri uri, HttpResponseMessage resp)
    {
        var cd = resp.Content.Headers.ContentDisposition;
        var cdName = cd?.FileNameStar ?? cd?.FileName;
        if (!string.IsNullOrWhiteSpace(cdName))
        {
            var decodedName = cd?.FileNameStar != null ? FileNaming.DecodeContentDispositionName(cdName) : cdName;
            var safe = FileNaming.Sanitize(decodedName.Trim('"', '\'', ' '));
            if (!string.IsNullOrWhiteSpace(safe))
            {
                if (!Path.HasExtension(safe))
                {
                    var extFromCd = FileNaming.ExtensionFromMime(resp.Content.Headers.ContentType?.MediaType);
                    if (extFromCd != null) return safe + extFromCd;
                }
                return safe;
            }
        }

        var fromUri = Uri.UnescapeDataString(Path.GetFileName(uri.LocalPath));
        var safeUri = FileNaming.Sanitize(fromUri);
        if (!string.IsNullOrWhiteSpace(safeUri) && Path.HasExtension(safeUri)) return safeUri;

        var ext = ExtensionFromMime(resp.Content.Headers.ContentType?.MediaType);
        var baseName = string.IsNullOrWhiteSpace(safeUri) ? "download" : safeUri;
        return ext != null ? baseName + ext : baseName;
    }

    public async Task<PlaylistMetadata?> FetchPlaylistMetadataAsync(string url, CancellationToken ct = default)
    {
        var ytDlp = Tools.FindYtDlp();
        if (ytDlp == null) return null;
        var startInfo = new ProcessStartInfo
        {
            FileName = ytDlp,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        startInfo.Environment["PYTHONIOENCODING"] = "utf-8";
        foreach (var arg in new[] { "--ignore-config", "--no-warnings", "--flat-playlist", "--yes-playlist",
                     "--dump-single-json", "--skip-download", "--", url })
            startInfo.ArgumentList.Add(arg);
        using var process = new Process { StartInfo = startInfo };
        using var reg = ct.Register(() =>
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
        });
        try
        {
            process.Start();
            var outputTask = process.StandardOutput.ReadToEndAsync(ct);
            var errorTask = process.StandardError.ReadToEndAsync(ct);
            await process.WaitForExitAsync(ct);
            var output = await outputTask;
            await errorTask;
            if (process.ExitCode != 0 || string.IsNullOrWhiteSpace(output)) return null;
            var metadata = ParsePlaylistMetadata(output);
            if (metadata == null) return null;
            if (metadata.KnownDurationCount < Math.Ceiling(metadata.VideoCount / 2.0))
                await FillMissingDurationsAsync(ytDlp, url, metadata, ct).ConfigureAwait(false);
            return metadata;
        }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
            throw;
        }
        catch { return null; }
    }

    public static PlaylistMetadata? ParsePlaylistMetadata(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            var type = root.TryGetProperty("_type", out var typeElement) ? typeElement.GetString() : null;
            var entries = root.TryGetProperty("entries", out var entriesElement) &&
                          entriesElement.ValueKind == JsonValueKind.Array
                ? entriesElement.EnumerateArray().ToList() : new List<JsonElement>();
            var isPlaylist = type == "playlist" || entries.Count > 0;
            var name = root.TryGetProperty("playlist_title", out var playlistTitle) ? playlistTitle.GetString()
                : root.TryGetProperty("title", out var title) ? title.GetString() : null;
            var result = new PlaylistMetadata { Name = name ?? "", IsPlaylist = isPlaylist };
            var number = 1;
            foreach (var entry in entries)
            {
                var entryName = entry.TryGetProperty("title", out var entryTitle) ? entryTitle.GetString() : null;
                if (string.IsNullOrWhiteSpace(entryName)) entryName = entry.TryGetProperty("id", out var entryId) ? entryId.GetString() : null;
                double? duration = entry.TryGetProperty("duration", out var durationElement) &&
                                   durationElement.ValueKind == JsonValueKind.Number &&
                                   durationElement.TryGetDouble(out var seconds) ? seconds : null;
                result.Entries.Add(new PlaylistEntry
                {
                    Number = number++,
                    TotalCount = entries.Count,
                    Id = entry.TryGetProperty("id", out var id) ? id.GetString() ?? "" : "",
                    Name = entryName ?? "",
                    DurationSeconds = duration
                });
            }
            if (!isPlaylist && entries.Count == 0)
            {
                result.Entries.Add(new PlaylistEntry
                {
                    Number = 1,
                    TotalCount = 1,
                    Id = root.TryGetProperty("id", out var id) ? id.GetString() ?? "" : "",
                    Name = name ?? "",
                    DurationSeconds = root.TryGetProperty("duration", out var duration) && duration.ValueKind == JsonValueKind.Number &&
                                      duration.TryGetDouble(out var seconds) ? seconds : null
                });
            }
            return result;
        }
        catch { return null; }
    }

    private static async Task FillMissingDurationsAsync(string ytDlp, string url, PlaylistMetadata metadata, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        var startInfo = new ProcessStartInfo
        {
            FileName = ytDlp,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var arg in new[] { "--ignore-config", "--no-warnings", "--skip-download", "--print", "%(id)s|%(duration)s",
                     "--playlist-items", "1-50", "--", url })
            startInfo.ArgumentList.Add(arg);
        using var process = new Process { StartInfo = startInfo };
        using var reg = timeout.Token.Register(() =>
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
        });
        try
        {
            if (!process.Start()) return;
            var outputTask = process.StandardOutput.ReadToEndAsync(timeout.Token);
            var errorTask = process.StandardError.ReadToEndAsync(timeout.Token);
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            var output = await outputTask.ConfigureAwait(false);
            await errorTask.ConfigureAwait(false);
            if (process.ExitCode != 0) return;
            var durations = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var parts = line.Split('|', 2);
                if (parts.Length == 2 && double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds))
                    durations[parts[0]] = seconds;
            }
            foreach (var entry in metadata.Entries.Where(entry => !entry.DurationSeconds.HasValue && durations.ContainsKey(entry.Id)))
                entry.DurationSeconds = durations[entry.Id];
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
        }
        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
            throw;
        }
    }

    public void Pause(DownloadJob job)
    {
        if (job.State != JobState.Downloading && job.State != JobState.Resolving) return;
        job.PauseRequested = true;
        try { job.Cts?.Cancel(); } catch { }
    }

    public void Cancel(DownloadJob job)
    {
        if (job.State == JobState.Downloading || job.State == JobState.Resolving)
        {
            job.PauseRequested = false;
            try { job.Cts?.Cancel(); } catch { }
            return;
        }
        if (job.State == JobState.Queued || job.State == JobState.Paused || job.State == JobState.Failed)
        {
            DeletePartial(job);
            SetState(job, JobState.Canceled, L["StatusCanceled"]);
            Notify(job, L.Format("CancelMsgDetail", job.Name));
        }
    }

    private void SetState(DownloadJob job, JobState state, string status)
    {
        job.State = state;
        job.Status = status;
        JobChanged?.Invoke(job);
    }

    private async Task<HttpResponseMessage> SendDownloadRequestWithRetryAsync(DownloadJob job, string url, long existing, CancellationToken ct)
    {
        Exception? lastError = null;
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            if (existing > 0)
            {
                request.Headers.Range = new RangeHeaderValue(existing, null);
                if (TryBuildIfRange(job, out var condition))
                    request.Headers.IfRange = condition;
            }
            try
            {
                var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
                var code = (int)response.StatusCode;
                var retryableStatus = code is 408 or 429 ||
                    (code >= 500 && code is not 501 and not 505);
                if (retryableStatus && attempt < 3)
                {
                    var delay = response.Headers.RetryAfter?.Delta
                        ?? (response.Headers.RetryAfter?.Date is DateTimeOffset date ? date - DateTimeOffset.UtcNow : (TimeSpan?)null)
                        ?? TimeSpan.FromSeconds(Math.Pow(2, attempt - 1));
                    if (delay < TimeSpan.Zero) delay = TimeSpan.Zero;
                    if (delay > TimeSpan.FromSeconds(30)) delay = TimeSpan.FromSeconds(30);
                    response.Dispose();
                    Notify(job, L.Format("RetryingDownload", attempt, 3));
                    await Task.Delay(delay, ct).ConfigureAwait(false);
                    continue;
                }
                return response;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch (Exception ex) when (RetryPolicy.ShouldRetry(ex, attempt))
            {
                lastError = ex;
                Notify(job, L.Format("RetryingDownload", attempt, 3));
                await Task.Delay(TimeSpan.FromSeconds(Math.Pow(2, attempt - 1)), ct).ConfigureAwait(false);
            }
        }
        throw lastError ?? new HttpRequestException("Download request failed.");
    }

    private void Notify(DownloadJob job, string message) => Notification?.Invoke(job, message);

    private async Task<bool> ShouldUseYtDlpAsync(Uri uri, CancellationToken ct)
    {
        var host = uri.Host.ToLowerInvariant();
        if (MediaHosts.Contains(host) || host.EndsWith(".youtube.com") || host.EndsWith(".soundcloud.com"))
            return true;

        if (FileCategorizer.IsKnownDirectExtension(uri))
            return false;

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Head, uri);
            using var resp = await ProbeHttp.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
            var mediaType = resp.Content.Headers.ContentType?.MediaType ?? "";
            if (mediaType.StartsWith("text/html", StringComparison.OrdinalIgnoreCase))
                return Tools.FindYtDlp() != null;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch { }

        return false;
    }

    public static bool IsKnownDirectExtension(Uri uri)
        => FileCategorizer.IsKnownDirectExtension(uri);

    // ---------------------------------------------------------------------
    // Direct HTTP download (resumable, with Range support)
    // ---------------------------------------------------------------------

    private async Task DownloadDirectAsync(DownloadJob job, Uri uri, CancellationToken ct)
    {
        var folder = job.OutputFolder;
        Directory.CreateDirectory(folder);

        string finalPath;
        if (!string.IsNullOrWhiteSpace(job.FilePath) && File.Exists(job.FilePath) &&
            IsPathInside(job.FilePath, folder))
        {
            finalPath = job.FilePath;
        }
        else
        {
            var detectedName = await GetRemoteFileNameAsync(uri, ct);
            var name = detectedName;
            if (!string.IsNullOrWhiteSpace(job.CustomFileName))
            {
                var custom = FileNaming.Sanitize(job.CustomFileName);
                if (!string.IsNullOrWhiteSpace(custom))
                {
                    if (!Path.HasExtension(custom) && Path.HasExtension(detectedName))
                        custom += Path.GetExtension(detectedName);
                    name = custom;
                }
            }
            var safeName = FileNaming.Sanitize(name);
            if (string.IsNullOrWhiteSpace(safeName)) safeName = "download";
            finalPath = FileNaming.UniquePath(Path.Combine(folder, safeName));
            if (!IsPathInside(finalPath, folder))
                finalPath = FileNaming.UniquePath(Path.Combine(folder, "download"));
        }

        job.Name = Path.GetFileName(finalPath);
        job.FilePath = finalPath;
        SetState(job, JobState.Downloading, L["StatusDownloading"]);
        await DownloadToFileAsync(job, uri.AbsoluteUri, finalPath, ct);

        if (job.PauseRequested)
            throw new OperationCanceledException();

        if (!HasProducedFile(finalPath, out var finalSize))
            throw new IncompleteDownloadException(0, job.ExpectedBytes ?? 0);
        if (job.ExpectedBytes is long expectedSize && !IsTransferComplete(finalSize, expectedSize))
            throw new IncompleteDownloadException(finalSize, expectedSize);

        job.BytesReceived = finalSize;
        job.TotalBytes = finalSize;
        job.DownloadedText = FormatBytes(finalSize);
        job.Progress = 100;
        job.ProgressText = "100%";
        job.RemainingText = "0";
        SetState(job, JobState.Completed, L["StatusDone"]);
        Notify(job, L.Format("DoneMsgDetail", job.Name, job.OutputFolder));
    }

    private async Task<string> GetRemoteFileNameAsync(Uri uri, CancellationToken ct)
    {
        var fallback = Uri.UnescapeDataString(Path.GetFileName(uri.LocalPath));
        fallback = FileNaming.Sanitize(fallback);
        if (string.IsNullOrWhiteSpace(fallback)) fallback = "download";

        string? mime = null;
        foreach (var method in new[] { HttpMethod.Head, HttpMethod.Get })
        {
            try
            {
                using var req = new HttpRequestMessage(method, uri);
                if (method == HttpMethod.Get) req.Headers.Range = new RangeHeaderValue(0, 0);
                using var resp = await ProbeHttp.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
                if (!resp.IsSuccessStatusCode && resp.StatusCode != HttpStatusCode.PartialContent) continue;
                mime = resp.Content.Headers.ContentType?.MediaType;

                var remoteName = ExtractFileNameFromResponse(uri, resp);
                if (!string.IsNullOrWhiteSpace(remoteName))
                {
                    var safe = FileNaming.Sanitize(remoteName);
                    if (!string.IsNullOrWhiteSpace(safe) && Path.HasExtension(safe)) return safe;
                    if (!string.IsNullOrWhiteSpace(safe))
                    {
                        var mimeExt = ExtensionFromMime(mime);
                        return mimeExt != null ? safe + mimeExt : safe;
                    }
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
            catch { }
        }

        if (!Path.HasExtension(fallback))
        {
            var ext = ExtensionFromMime(mime);
            if (ext != null) fallback += ext;
        }
        return fallback;
    }

    private static string? ExtensionFromMime(string? mime) => FileNaming.ExtensionFromMime(mime);

    private async Task DownloadToFileAsync(DownloadJob job, string url, string filePath, CancellationToken ct)
    {
        long existing = 0;
        if (File.Exists(filePath)) existing = new FileInfo(filePath).Length;

        using var response = await SendDownloadRequestWithRetryAsync(job, url, existing, ct);

        // A 416 carries the real total in Content-Range, not in Content-Length.
        var knownTotal = response.Content.Headers.ContentRange?.Length
                         ?? response.Content.Headers.ContentLength;
        var resume = RetryPolicy.Decide(existing, response.StatusCode, knownTotal);

        if (response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable
            && resume.Action != ResumeAction.Completed)
        {
            if (existing > 0)
            {
                // The partial file does not belong to the current remote file: throw it away and start over.
                DeleteWithPartials(filePath, job.OutputFolder);
                job.BytesReceived = 0;
                job.TotalBytes = 0;
                await DownloadToFileAsync(job, url, filePath, ct).ConfigureAwait(false);
                return;
            }
            response.EnsureSuccessStatusCode();
        }
        if (resume.Action == ResumeAction.Append)
        {
            // Never append when the server answered for another offset or another version of the file.
            var etag = response.Headers.ETag;
            var strongEtagMatches = etag is { IsWeak: false } &&
                !string.IsNullOrWhiteSpace(job.ResumeETag) &&
                string.Equals(job.ResumeETag, etag.Tag, StringComparison.Ordinal);
            var lastModifiedMatches = job.ResumeLastModified is DateTimeOffset saved &&
                response.Content.Headers.LastModified is DateTimeOffset current &&
                saved == current;
            if (!RangeStartsAt(existing, response.Content.Headers.ContentRange?.From)
                || (!strongEtagMatches && !lastModifiedMatches))
            {
                // The server sent a different partial range; request the whole file from byte 0.
                DeleteWithPartials(filePath, job.OutputFolder);
                job.BytesReceived = 0;
                job.TotalBytes = 0;
                await DownloadToFileAsync(job, url, filePath, ct).ConfigureAwait(false);
                return;
            }
        }
        else
        {
            job.ResumeETag = response.Headers.ETag is { IsWeak: false } strong ? strong.Tag : null;
            job.ResumeLastModified = response.Content.Headers.LastModified;
        }
        if (resume.Action == ResumeAction.Completed)
        {
            job.BytesReceived = existing;
            job.TotalBytes = existing;
            job.DownloadedText = FormatBytes(existing);
            job.RemainingText = "0";
            return;
        }

        response.EnsureSuccessStatusCode();
        if (LooksLikeWebPage(response.Content.Headers.ContentType?.MediaType, filePath))
            throw new EngineException("web page returned instead of a file");
        bool isPartial = resume.Action == ResumeAction.Append;
        if (!isPartial) existing = 0;

        long total = -1;
        if (isPartial && response.Content.Headers.ContentRange?.Length is long fullLength && fullLength > 0)
            total = fullLength;
        else if (response.Content.Headers.ContentLength.HasValue)
            total = isPartial ? existing + response.Content.Headers.ContentLength.Value : response.Content.Headers.ContentLength.Value;

        job.TotalBytes = total;
        job.BytesReceived = existing;

        var mode = (existing > 0 && isPartial) ? FileMode.Append : FileMode.Create;
        await using var fs = new FileStream(filePath, mode, FileAccess.Write, FileShare.Read, 81920, useAsync: true);
        await using var stream = await response.Content.ReadAsStreamAsync(ct);

        var buffer = new byte[81920];
        var sw = Stopwatch.StartNew();
        long lastReportBytes = existing;
        long lastReportTicks = sw.ElapsedTicks;
        double smoothedSpeed = 0;

        while (true)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), ct);
            if (read <= 0) break;
            await fs.WriteAsync(buffer.AsMemory(0, read), ct);
            existing += read;
            job.BytesReceived = existing;

            long elapsedTicks = sw.ElapsedTicks - lastReportTicks;
            if (elapsedTicks >= Stopwatch.Frequency / 4)
            {
                long deltaBytes = existing - lastReportBytes;
                double secs = (double)elapsedTicks / Stopwatch.Frequency;
                double instSpeed = secs > 0 ? deltaBytes / secs : 0;
                smoothedSpeed = smoothedSpeed <= 0 ? instSpeed : (smoothedSpeed * 0.7 + instSpeed * 0.3);
                lastReportBytes = existing;
                lastReportTicks = sw.ElapsedTicks;

                job.DownloadedText = FormatBytes(existing);
                job.SpeedText = smoothedSpeed > 0 ? FormatBytes((long)smoothedSpeed) + L["SpeedUnit"] : "";
                if (total > 0)
                {
                    job.Progress = Math.Min(100, existing * 100.0 / total);
                    job.ProgressText = job.Progress.ToString("0.0", CultureInfo.InvariantCulture) + "%";
                    long remaining = Math.Max(0, total - existing);
                    job.RemainingText = FormatBytes(remaining);
                    if (smoothedSpeed > 0)
                        job.RemainingText += " (" + FormatEta(TimeSpan.FromSeconds(remaining / smoothedSpeed)) + ")";
                }
                else
                {
                    job.ProgressText = job.DownloadedText;
                    job.RemainingText = L["Unknown"];
                }
                job.Status = L["StatusDownloading"] + " " + job.ProgressText;
                JobChanged?.Invoke(job);
            }
        }

        // The transfer ended: verify it against every length we know before declaring success.
        var produced = HasProducedFile(filePath, out var written);
        var expected = total > 0 ? total : job.ExpectedBytes ?? 0;
        job.BytesReceived = written;
        job.DownloadedText = FormatBytes(written);
        job.TotalBytes = expected > 0 ? expected : written;

        if (!produced || (expected > 0 && !IsTransferComplete(written, expected)))
        {
            job.Progress = expected > 0 ? Math.Min(99, written * 100.0 / expected) : 0;
            job.ProgressText = job.Progress.ToString("0.0", CultureInfo.InvariantCulture) + "%";
            job.RemainingText = expected > 0 ? FormatBytes(Math.Max(0, expected - written)) : L["Unknown"];
            JobChanged?.Invoke(job);
            throw new IncompleteDownloadException(written, expected);
        }

        job.Progress = 100;
        job.ProgressText = "100%";
        job.RemainingText = "0";
        JobChanged?.Invoke(job);
    }

    // ---------------------------------------------------------------------
    // yt-dlp engine (YouTube, SoundCloud, and other media sites)
    // ---------------------------------------------------------------------

    public static IReadOnlyList<string> BuildYtDlpArguments(string format, string? ffmpegPath, string url, string folder, string missingFfmpegMessage,
        string? playlistItems = null, bool playlistMode = false, string? cookiesBrowser = null)
    {
        var args = new List<string>
        {
            "--ignore-config", "--newline", "--no-colors", "--progress", "--continue",
            "--socket-timeout", "20", "--retries", "10", "--fragment-retries", "10", "--concurrent-fragments", "4",
            "--windows-filenames", "--no-mtime", "--encoding", "utf-8", "--progress-template",
            "download:@@PROG@@%(progress._percent_str)s|%(progress.downloaded_bytes)s|%(progress.total_bytes)s|%(progress.total_bytes_estimate)s|%(progress.speed)s|%(progress.eta)s",
            "--paths", folder, "--output", "%(title).150B [%(id)s].%(ext)s"
        };
        format = string.IsNullOrWhiteSpace(format) ? "best" : format;
        var ffmpegDir = string.IsNullOrWhiteSpace(ffmpegPath) ? null : Path.GetDirectoryName(ffmpegPath)!;
        if (format is "mp3" or "m4a" or "wav")
        {
            if (ffmpegDir == null) throw new InvalidOperationException(missingFfmpegMessage);
            args.AddRange(new[] { "--ffmpeg-location", ffmpegDir, "--extract-audio", "--audio-format", format });
            if (format == "mp3") args.AddRange(new[] { "--audio-quality", "0" });
        }
        else if (format == "audio")
        {
            args.AddRange(new[] { "--format", "ba[ext=m4a]/ba/b" });
        }
        else
        {
            int? height = format switch { "1080" => 1080, "720" => 720, "480" => 480, "360" => 360, _ => null };
            if (ffmpegDir != null)
            {
                args.AddRange(new[] { "--ffmpeg-location", ffmpegDir, "--format" });
                args.Add(height is int h
                    ? $"bv*[height<={h}][ext=mp4]+ba[ext=m4a]/bv*[height<={h}]+ba/b[height<={h}]/b[height<={h}]/b"
                    : "bv*[ext=mp4]+ba[ext=m4a]/b[ext=mp4]/bv*+ba/b");
                args.AddRange(new[] { "--merge-output-format", "mp4" });
            }
            else
            {
                args.AddRange(new[] { "--format", height is int h2
                    ? $"b[height<={h2}][ext=mp4]/b[height<={h2}]/b"
                    : "b[ext=mp4]/b" });
            }
        }
        if (!string.IsNullOrWhiteSpace(cookiesBrowser) && !cookiesBrowser.Equals("none", StringComparison.OrdinalIgnoreCase))
        {
            var browser = cookiesBrowser.Trim().ToLowerInvariant();
            if (browser is "edge" or "chrome" or "firefox")
                args.AddRange(new[] { "--cookies-from-browser", browser });
        }
        if (playlistMode)
        {
            args.Add("--yes-playlist");
            if (!string.IsNullOrWhiteSpace(playlistItems) &&
                Regex.IsMatch(playlistItems, @"^[0-9,\-\s:]+$"))
                args.AddRange(new[] { "--playlist-items", playlistItems.Trim() });
        }
        else args.Add("--no-playlist");
        args.AddRange(new[] { "--", url });
        return args;
    }

    private async Task DownloadWithYtDlpAsync(DownloadJob job, string ytDlpPath, CancellationToken ct)
    {
        var folder = job.OutputFolder;
        Directory.CreateDirectory(folder);

        var ffmpeg = Tools.FindFfmpeg();
        var startInfo = new ProcessStartInfo
        {
            FileName = ytDlpPath,
            WorkingDirectory = folder,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8
        };
        startInfo.Environment["PYTHONIOENCODING"] = "utf-8";

        var format = string.IsNullOrWhiteSpace(job.FormatKey) ? "best" : job.FormatKey;
        foreach (var arg in BuildYtDlpArguments(format, ffmpeg, job.Url, folder, L["FormatRequiredFfmpeg"], job.PlaylistItems, job.PlaylistMode, job.CookiesBrowser))
            startInfo.ArgumentList.Add(arg);

        var destinations = new List<string>();
        var errors = new System.Collections.Concurrent.ConcurrentQueue<string>();
        string? finalPath = null;
        var alreadyExisted = false;
        double maxProgress = 0;

        using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        using var reg = ct.Register(() =>
        {
            try
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
            }
            catch { }
        });

        process.OutputDataReceived += (_, e) =>
        {
            if (string.IsNullOrEmpty(e.Data)) return;
            var line = e.Data;
            if (line.StartsWith("@@PROG@@", StringComparison.Ordinal))
            {
                HandleYtProgress(job, line, ref maxProgress);
                return;
            }
            if (line.StartsWith("[download] Destination:", StringComparison.OrdinalIgnoreCase))
            {
                var dest = line[(line.IndexOf(':') + 1)..].Trim();
                lock (destinations)
                {
                    if (!destinations.Contains(dest)) destinations.Add(dest);
                }
                if (!dest.Contains(".f", StringComparison.Ordinal) || dest.EndsWith(".mp4", StringComparison.OrdinalIgnoreCase))
                {
                    job.FilePath = dest;
                    job.Name = Path.GetFileName(dest);
                    JobChanged?.Invoke(job);
                }
            }
            else if (line.StartsWith("[download] ", StringComparison.OrdinalIgnoreCase) &&
                     line.Contains("has already been downloaded", StringComparison.OrdinalIgnoreCase))
            {
                var path = ExtractAlreadyDownloadedPath(line);
                if (!string.IsNullOrWhiteSpace(path))
                {
                    alreadyExisted = true;
                    finalPath = path;
                    job.FilePath = path;
                    job.Name = Path.GetFileName(path);
                    JobChanged?.Invoke(job);
                }
            }
            else if (line.Contains("Merging formats into", StringComparison.OrdinalIgnoreCase) ||
                     line.StartsWith("[ExtractAudio] Destination:", StringComparison.OrdinalIgnoreCase))
            {
                job.Status = line.Contains("Merging formats", StringComparison.OrdinalIgnoreCase)
                    ? L["StatusMerging"]
                    : L["ExtractAudioPending"];
                var path = ExtractPath(line);
                if (!string.IsNullOrWhiteSpace(path))
                {
                    finalPath = path;
                    job.FilePath = path;
                    job.Name = Path.GetFileName(path);
                }
                JobChanged?.Invoke(job);
            }
            else if (line.Contains("ERROR:", StringComparison.OrdinalIgnoreCase))
            {
                errors.Enqueue(line.Trim());
            }
        };
        process.ErrorDataReceived += (_, e) =>
        {
            if (string.IsNullOrEmpty(e.Data)) return;
            var line = e.Data.Trim();
            if (line.Contains("ERROR:", StringComparison.OrdinalIgnoreCase)) errors.Enqueue(line);
        };

        if (!process.Start()) throw new InvalidOperationException(L["ToolMissing"]);
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        SetState(job, JobState.Downloading, L["StatusDownloading"]);

        try
        {
            await process.WaitForExitAsync(ct);
        }

        catch (OperationCanceledException)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); } catch { }
            try { await process.WaitForExitAsync(CancellationToken.None); } catch { }
            CleanupOnCancel(job, destinations, finalPath, alreadyExisted);
            throw;
        }

        // Flush async output
        try { process.WaitForExit(); } catch { }

        if (ct.IsCancellationRequested)
        {
            CleanupOnCancel(job, destinations, finalPath, alreadyExisted);
            throw new OperationCanceledException(ct);
        }

        if (process.ExitCode != 0)
        {
            var detail = errors.LastOrDefault();
            if (string.IsNullOrWhiteSpace(detail)) detail = L["ExtractError"];
            throw new EngineException(detail);
        }

        if (!string.IsNullOrWhiteSpace(finalPath))
        {
            job.FilePath = finalPath;
            job.Name = Path.GetFileName(finalPath);
        }
        if (!HasProducedFile(job.FilePath, out var producedBytes))
            throw new EngineException("download finished without producing a file");
        job.Progress = 100;
        job.ProgressText = "100%";
        job.DownloadedText = FormatBytes(producedBytes);
        job.RemainingText = "0";
        job.SpeedText = "";
        SetState(job, JobState.Completed, L["StatusDone"]);
        Notify(job, L.Format("DoneMsgDetail", job.Name, job.OutputFolder));
    }

    private void HandleYtProgress(DownloadJob job, string line, ref double maxProgress)
    {
        var payload = line["@@PROG@@".Length..];
        var parts = payload.Split('|');
        if (parts.Length < 6) return;

        var pctText = parts[0].Trim().TrimEnd('%');
        if (double.TryParse(pctText, NumberStyles.Float, CultureInfo.InvariantCulture, out var pct))
        {
            // yt-dlp downloads video and audio streams separately and restarts the percentage for each;
            // keep the displayed progress monotonic so the bar never jumps backwards.
            maxProgress = Math.Max(maxProgress, Math.Clamp(pct, 0, 100));
            job.Progress = maxProgress;
            job.ProgressText = job.Progress.ToString("0.0", CultureInfo.InvariantCulture) + "%";
        }

        long downloaded = ParseLong(parts[1]);
        long total = ParseLong(parts[2]);
        if (total <= 0) total = ParseLong(parts[3]);
        double speed = ParseDouble(parts[4]);
        double eta = ParseDouble(parts[5]);

        if (downloaded >= 0) job.DownloadedText = FormatBytes(downloaded);
        if (speed > 0) job.SpeedText = FormatBytes((long)speed) + L["SpeedUnit"];

        long totalBytes = total > 0 ? total : job.TotalBytes;
        if (totalBytes > 0 && downloaded >= 0)
        {
            job.TotalBytes = totalBytes;
            var remaining = Math.Max(0, totalBytes - downloaded);
            var text = FormatBytes(remaining);
            if (eta > 0) text += " (" + FormatEta(TimeSpan.FromSeconds(eta)) + ")";
            job.RemainingText = text;
        }
        else if (eta > 0)
        {
            job.RemainingText = FormatEta(TimeSpan.FromSeconds(eta));
        }
        else
        {
            job.RemainingText = L["Unknown"];
        }

        job.Status = L["StatusDownloading"] + " " + job.ProgressText;
        JobChanged?.Invoke(job);
    }

    private static long ParseLong(string s)
    {
        if (long.TryParse(s.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var v)) return v;
        if (double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var d)) return (long)d;
        return -1;
    }

    private static double ParseDouble(string s)
    {
        if (double.TryParse(s.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var v)) return v;
        return -1;
    }

    private static string? ExtractPath(string line)
    {
        var m = Regex.Match(line, "\"(?<p>[^\"]+)\"");
        if (m.Success) return m.Groups["p"].Value;
        var idx = line.IndexOf("Destination:", StringComparison.OrdinalIgnoreCase);
        if (idx >= 0) return line[(idx + "Destination:".Length)..].Trim();
        return null;
    }

    private static string? ExtractAlreadyDownloadedPath(string line)
    {
        var marker = "has already been downloaded";
        var idx = line.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (idx > 0)
        {
            var prefix = line[..idx].Trim();
            if (prefix.StartsWith("[download]", StringComparison.OrdinalIgnoreCase))
                prefix = prefix["[download]".Length..].Trim();
            return prefix.Trim('"', ' ');
        }
        return ExtractPath(line);
    }

    private static bool IsPathInside(string path, string? folder)
    {
        if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(folder)) return false;
        try
        {
            var fullPath = Path.GetFullPath(path);
            var fullFolder = Path.GetFullPath(folder);
            if (!Path.IsPathFullyQualified(fullPath) || !Path.IsPathFullyQualified(fullFolder)) return false;
            var prefix = fullFolder.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return fullPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    private static void CleanupOnCancel(DownloadJob job, List<string> destinations, string? finalPath, bool alreadyExisted)
    {
        if (job.PauseRequested) return; // paused: keep partial files for resume

        lock (destinations)
        {
            foreach (var dest in destinations) DeleteWithPartials(dest, job.OutputFolder);
        }
        if (!alreadyExisted && !string.IsNullOrWhiteSpace(finalPath))
            DeleteWithPartials(finalPath, job.OutputFolder);
        if (!string.IsNullOrWhiteSpace(job.FilePath))
            DeleteWithPartials(job.FilePath, job.OutputFolder);
        job.FilePath = "";
    }

    private static void DeleteWithPartials(string path, string? ownedFolder = null)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            if (ownedFolder != null && !IsPathInside(path, ownedFolder)) return;
            foreach (var candidate in new[] { path, path + ".part", path + ".ytdl", path + ".temp" })
                if (File.Exists(candidate)) File.Delete(candidate);
            var directory = Path.GetDirectoryName(path);
            var baseName = Path.GetFileName(path);
            if (!string.IsNullOrWhiteSpace(directory) && !string.IsNullOrWhiteSpace(baseName) && Directory.Exists(directory))
            {
                foreach (var extra in Directory.EnumerateFiles(directory, baseName + ".*.part"))
                    File.Delete(extra);
            }
        }
        catch { }
    }

    private void DeletePartial(DownloadJob job)
    {
        if (!string.IsNullOrWhiteSpace(job.FilePath))
        {
            DeleteWithPartials(job.FilePath, job.OutputFolder);
            job.FilePath = "";
        }
    }

    // ---------------------------------------------------------------------
    // Helpers
    // ---------------------------------------------------------------------

    /// <summary>True when the bytes on disk satisfy every length we know about.</summary>
    public static bool IsTransferComplete(long writtenBytes, long expectedBytes)
        => writtenBytes > 0 && (expectedBytes <= 0 || writtenBytes >= expectedBytes);

    /// <summary>Appending is only safe when the server answered for the exact offset we hold.</summary>
    public static bool RangeStartsAt(long existingBytes, long? rangeFrom)
        => rangeFrom is null || rangeFrom == existingBytes;

    /// <summary>Appending is only safe when a validator is present on both sides and matches exactly.</summary>
    public static bool ValidatorMatches(string? expected, string? actual)
    {
        if (string.IsNullOrWhiteSpace(expected) || string.IsNullOrWhiteSpace(actual))
            return true;
        return string.Equals(expected, actual, StringComparison.Ordinal);
    }

    private static bool TryBuildIfRange(DownloadJob job, out RangeConditionHeaderValue condition)
    {
        condition = null!;
        if (!string.IsNullOrWhiteSpace(job.ResumeETag)
            && EntityTagHeaderValue.TryParse(job.ResumeETag, out var tag) && tag is not null)
        {
            condition = new RangeConditionHeaderValue(tag);
            return true;
        }
        if (job.ResumeLastModified is DateTimeOffset lastModified)
        {
            condition = new RangeConditionHeaderValue(lastModified);
            return true;
        }
        return false;
    }

    /// <summary>True when the path holds a real, non-empty file.</summary>
    public static bool HasProducedFile(string? path, out long length)
    {
        length = 0;
        if (string.IsNullOrWhiteSpace(path)) return false;
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists) return false;
            length = info.Length;
            return length > 0;
        }
        catch
        {
            return false;
        }
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes < 0) return "";
        string[] units = { "B", "KB", "MB", "GB", "TB" };
        double val = bytes;
        int u = 0;
        while (val >= 1024 && u < units.Length - 1) { val /= 1024; u++; }
        return (u == 0 ? val.ToString("0", CultureInfo.InvariantCulture) : val.ToString("0.##", CultureInfo.InvariantCulture)) + " " + units[u];
    }

    private static string FormatEta(TimeSpan ts)
    {
        if (ts.TotalHours >= 1) return ts.ToString(@"h\:mm\:ss");
        return ts.ToString(@"m\:ss");
    }

    private sealed class EngineException(string technicalDetails) : Exception(technicalDetails)
    {
        public string TechnicalDetails { get; } = technicalDetails;
    }

    private sealed class IncompleteDownloadException(long received, long expected)
        : Exception($"incomplete download: {received} of {expected} bytes")
    {
        public long Received { get; } = received;
        public long Expected { get; } = expected;
    }
}
