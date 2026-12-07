using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Jellyfin.Plugin.Projectionist.Configuration;
using Jellyfin.Plugin.Projectionist.Services;
using MediaBrowser.Common.Api;
using MediaBrowser.Controller.Library;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Projectionist.Api;

/// <summary>
/// REST endpoints powering the custom admin UI.
/// All endpoints live under /Plugins/Projectionist/.
/// </summary>
[ApiController]
[Authorize(Policy = Policies.RequiresElevation)]
[Route("Plugins/Projectionist")]
[Produces("application/json")]
public sealed class ProjectionistController : ControllerBase
{
    private readonly ILogger<ProjectionistController> _logger;
    private readonly PrerollDiscoveryService _discovery;
    private readonly PrerollSelector _selector;
    private readonly ILibraryManager _libraryManager;
    private readonly HiddenLibraryManager _hiddenLibrary;
    private readonly StatsStore _stats;
    private readonly IUserManager _userManager;
    private readonly FeatureOptOutStore _optOuts;
    private readonly PostRollService _postRoll;
    private readonly ComingSoonPicker _comingSoon;
    private readonly LoudnessAnalyzer _loudness;

    public ProjectionistController(
        ILogger<ProjectionistController> logger,
        PrerollDiscoveryService discovery,
        PrerollSelector selector,
        ILibraryManager libraryManager,
        HiddenLibraryManager hiddenLibrary,
        StatsStore stats,
        IUserManager userManager,
        FeatureOptOutStore optOuts,
        PostRollService postRoll,
        ComingSoonPicker comingSoon,
        LoudnessAnalyzer loudness)
    {
        _logger = logger;
        _discovery = discovery;
        _selector = selector;
        _libraryManager = libraryManager;
        _hiddenLibrary = hiddenLibrary;
        _stats = stats;
        _userManager = userManager;
        _optOuts = optOuts;
        _postRoll = postRoll;
        _comingSoon = comingSoon;
        _loudness = loudness;
    }

    /// <summary>Return the live plugin configuration.</summary>
    [HttpGet("Config")]
    public ActionResult<PluginConfiguration> GetConfig()
    {
        var cfg = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        return Ok(cfg);
    }

    /// <summary>Persist the supplied configuration.</summary>
    [HttpPost("Config")]
    public async Task<ActionResult> SaveConfig([FromBody] PluginConfiguration cfg)
    {
        if (cfg is null)
        {
            return BadRequest("Body required");
        }
        if (Plugin.Instance is null)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Plugin not initialized");
        }
        Plugin.Instance.UpdateConfiguration(cfg);
        _discovery.InvalidateCache();
        // Make sure the hidden library tracks the configured folder. This is what
        // actually makes the prerolls streamable.
        await _hiddenLibrary.EnsureAsync(cfg);
        return NoContent();
    }

    /// <summary>Manually (re)build the hidden Jellyfin library at the configured folder.</summary>
    [HttpPost("SetupLibrary")]
    public async Task<ActionResult<LibraryStatus>> SetupLibrary()
    {
        var cfg = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        await _hiddenLibrary.EnsureAsync(cfg);
        return Ok(_hiddenLibrary.GetStatus(cfg));
    }

    /// <summary>Remove the hidden Jellyfin library if it exists.</summary>
    [HttpPost("RemoveLibrary")]
    public async Task<ActionResult> RemoveLibrary()
    {
        await _hiddenLibrary.RemoveIfExistsAsync();
        return NoContent();
    }

    /// <summary>Returns the status of the hidden Jellyfin library.</summary>
    [HttpGet("LibraryStatus")]
    public ActionResult<LibraryStatus> GetLibraryStatus()
    {
        var cfg = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        return Ok(_hiddenLibrary.GetStatus(cfg));
    }

    /// <summary>List all preroll files currently discoverable across all configured folders.</summary>
    [HttpGet("Prerolls")]
    public ActionResult<DiscoveryResult> ListPrerolls()
    {
        var cfg = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        var items = _discovery.Discover(cfg);
        var folders = PrerollDiscoveryService.ResolveFolders(cfg);
        var folder = !string.IsNullOrWhiteSpace(cfg.PrerollFolderPath)
            ? cfg.PrerollFolderPath
            : string.Join(", ", folders.Select(f => f.Path));
        var folderExists = folders.Count > 0 && folders.All(f => Directory.Exists(f.Path));

        return Ok(new DiscoveryResult
        {
            FolderPath = folder,
            FolderExists = folderExists,
            Count = items.Count,
            TotalSizeBytes = items.Sum(i => i.FileSizeBytes),
            Folders = folders.Select(f => f.Path).ToList(),
            Files = items.Select(i => new DiscoveryFile
            {
                FileName = i.FileName,
                Path = i.Path,
                SizeBytes = i.FileSizeBytes,
                LastModifiedUtc = i.LastModifiedUtc,
                Tags = i.Tags,
                Weight = i.Weight,
                Rating = i.Rating,
                SourceFolder = i.SourceFolder,
            }).ToList(),
        });
    }

    // Per-process key for preview links. A <video> element can't send the
    // Authorization header (Jellyfin 12 accepts nothing else), so the admin
    // asks for a signed, short-lived link and the browser streams from it
    // with ordinary range requests instead of downloading the whole clip
    // into a blob first.
    private static readonly byte[] PreviewKey = RandomNumberGenerator.GetBytes(32);
    private static readonly TimeSpan PreviewLinkLifetime = TimeSpan.FromHours(4);

    /// <summary>A signed link the admin page's video player can stream a preroll from.</summary>
    [HttpGet("Preview/{fileName}/Link")]
    public ActionResult<PreviewLink> GetPreviewLink([FromRoute] string fileName)
    {
        if (FindPreviewFile(fileName) is null) return NotFound();
        var exp = DateTimeOffset.UtcNow.Add(PreviewLinkLifetime).ToUnixTimeSeconds();
        return Ok(new PreviewLink
        {
            Path = "Plugins/Projectionist/PreviewStream/" + Uri.EscapeDataString(fileName),
            Exp = exp,
            Sig = SignPreview(fileName, exp),
        });
    }

    /// <summary>Stream a preroll from a signed preview link.</summary>
    [HttpGet("PreviewStream/{fileName}")]
    [AllowAnonymous]
    public ActionResult PreviewStream([FromRoute] string fileName, [FromQuery] long exp, [FromQuery] string? sig)
    {
        if (string.IsNullOrEmpty(sig) || exp < DateTimeOffset.UtcNow.ToUnixTimeSeconds()) return NotFound();
        var expected = Encoding.ASCII.GetBytes(SignPreview(fileName, exp));
        var given = Encoding.ASCII.GetBytes(sig);
        if (!CryptographicOperations.FixedTimeEquals(expected, given)) return NotFound();
        return ServePreview(fileName);
    }

    /// <summary>Stream a preroll for in-browser preview (header auth). Filename comes from the list endpoint.</summary>
    [HttpGet("Preview/{fileName}")]
    public ActionResult PreviewFile([FromRoute] string fileName) => ServePreview(fileName);

    private ActionResult ServePreview(string fileName)
    {
        var match = FindPreviewFile(fileName);
        if (match is null) return NotFound();
        var ext = System.IO.Path.GetExtension(match.FileName).ToLowerInvariant();
        var mime = ext switch
        {
            ".mp4" or ".m4v" => "video/mp4",
            ".webm" => "video/webm",
            ".mkv" => "video/x-matroska",
            ".mov" => "video/quicktime",
            ".avi" => "video/x-msvideo",
            _ => "application/octet-stream",
        };
        Response.Headers["Cache-Control"] = "private, max-age=3600";
        return PhysicalFile(match.Path, mime, enableRangeProcessing: true);
    }

    private Models.PrerollItem? FindPreviewFile(string fileName)
    {
        var cfg = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        var match = _discovery.Discover(cfg)
            .FirstOrDefault(i => string.Equals(i.FileName, fileName, StringComparison.OrdinalIgnoreCase));
        return match is not null && System.IO.File.Exists(match.Path) ? match : null;
    }

    private static string SignPreview(string fileName, long exp)
    {
        var data = Encoding.UTF8.GetBytes(fileName.ToLowerInvariant() + "|" + exp.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return Convert.ToHexString(HMACSHA256.HashData(PreviewKey, data));
    }

    /// <summary>Get aggregated playback stats.</summary>
    [HttpGet("Stats")]
    public ActionResult<StatsResponse> GetStats()
    {
        var snap = _stats.Snapshot();
        var users = _userManager.EnumerateAll().ToDictionary(u => u.Id, u => u.Username);
        var cfg = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        // When each clip joined the folder, so a new clip can be compared by
        // rate rather than by a lifetime total the old ones had months to build.
        var added = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in _discovery.Discover(cfg))
        {
            if (!added.TryGetValue(d.FileName, out var t) || d.LastModifiedUtc < t) added[d.FileName] = d.LastModifiedUtc;
        }
        var now = DateTime.UtcNow;
        var poolSize = Math.Max(1, added.Count);
        return Ok(new StatsResponse
        {
            TotalPlays = snap.TotalPlays,
            Files = snap.Files.Select(f =>
            {
                DateTime? addedUtc = added.TryGetValue(f.FileName, out var a) ? a : null;
                double? perWeek = addedUtc is null
                    ? null
                    : Math.Round(f.PlayCount / Math.Max(1.0, (now - addedUtc.Value).TotalDays) * 7, 1);
                StatsStore.Share? share = addedUtc is null ? null : _stats.ShareSince(f.FileName, addedUtc.Value);
                return new StatsFileEntry
                {
                    FileName = f.FileName,
                    PlayCount = f.PlayCount,
                    LastPlayedUtc = f.LastPlayedUtc,
                    SkipCount = f.SkipCount,
                    AvgSkipSeconds = f.AvgSkipSeconds,
                    SkipRate = f.SkipRate,
                    AddedUtc = addedUtc,
                    PlaysPerWeek = perWeek,
                    SharePercent = share is { AllPlays: > 0 } sh ? Math.Round(100.0 * sh.FilePlays / sh.AllPlays, 1) : null,
                    ShareFilePlays = share?.FilePlays,
                    ShareAllPlays = share?.AllPlays,
                    ShareSinceUtc = share?.FromDate,
                    FairSharePercent = Math.Round(100.0 / poolSize, 1),
                };
            }).ToList(),
            Users = snap.Users.Select(u => new StatsUserEntry
            {
                UserId = u.UserId,
                UserName = users.GetValueOrDefault(u.UserId, "(deleted)"),
                PlayCount = u.PlayCount,
            }).ToList(),
        });
    }

    /// <summary>Reset all stats counters.</summary>
    [HttpPost("Stats/Reset")]
    public ActionResult ResetStats()
    {
        _stats.Reset();
        return NoContent();
    }

    /// <summary>List all Jellyfin users (for the per-user rule UI).</summary>
    [HttpGet("Users")]
    public ActionResult<IEnumerable<UserBrief>> ListUsers()
    {
        var users = _userManager.EnumerateAll()
            .Select(u => new UserBrief { Id = u.Id, Name = u.Username })
            .OrderBy(u => u.Name)
            .ToList();
        return Ok(users);
    }

    /// <summary>List Jellyfin libraries (for per-library rule UI).</summary>
    [HttpGet("Libraries")]
    public ActionResult<IEnumerable<LibraryBrief>> ListLibraries()
    {
        var vfolders = _libraryManager.GetVirtualFolders()
            .Where(v => !string.Equals(v.Name, HiddenLibraryManager.LibraryName, StringComparison.OrdinalIgnoreCase))
            .Select(v => new LibraryBrief { Name = v.Name })
            .OrderBy(v => v.Name)
            .ToList();
        return Ok(vfolders);
    }

    /// <summary>Validate the current configuration and return user-actionable problems.</summary>
    [HttpGet("Validate")]
    public ActionResult<ValidationResult> Validate()
    {
        var cfg = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        var problems = new List<string>();
        var folders = PrerollDiscoveryService.ResolveFolders(cfg);
        if (folders.Count == 0)
        {
            problems.Add("No preroll folders configured. Set the Preroll folder path.");
        }
        else
        {
            foreach (var f in folders)
            {
                if (!Directory.Exists(f.Path))
                    problems.Add($"Folder does not exist or is unreadable: {f.Path}");
            }
        }
        var items = _discovery.Discover(cfg);
        if (folders.Count > 0 && items.Count == 0)
        {
            problems.Add("Preroll folder exists but contains no playable video files. Check Allowed extensions.");
        }
        if (cfg.PrerollCount <= 0)
        {
            problems.Add("Preroll count is 0; no prerolls will play. Increase to at least 1.");
        }
        if (!cfg.EnableForMovies && !cfg.EnableForEpisodes && !cfg.EnableForMusicVideos)
        {
            problems.Add("All content types are disabled — prerolls will never trigger.");
        }
        var libStatus = _hiddenLibrary.GetStatus(cfg);
        if (folders.Count > 0 && !libStatus.LibraryExists)
        {
            problems.Add("Hidden library is not set up. Click 'Set up library' so playback can resolve preroll items.");
        }
        else if (folders.Count > 0 && !libStatus.LibraryMatchesFolder)
        {
            problems.Add("Hidden library locations do not match the configured preroll folders. Click 'Set up library' to rebuild it.");
        }
        return Ok(new ValidationResult
        {
            Ok = problems.Count == 0,
            Problems = problems,
        });
    }

    /// <summary>Force a re-scan of the preroll folder (busts the cache).</summary>
    [HttpPost("Rescan")]
    public ActionResult Rescan()
    {
        _discovery.InvalidateCache();
        return NoContent();
    }

    /// <summary>
    /// Simulate the selection process — returns which file(s) WOULD be picked
    /// right now under the current config. Useful for UI preview.
    /// </summary>
    [HttpGet("Preview")]
    public ActionResult<IEnumerable<DiscoveryFile>> Preview()
    {
        var cfg = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        var pool = _discovery.Discover(cfg);
        if (pool.Count == 0)
        {
            return Ok(Array.Empty<DiscoveryFile>());
        }
        var picks = _selector.Select(pool, Math.Max(1, cfg.PrerollCount), cfg.SelectionMode);
        return Ok(picks.Select(p => new DiscoveryFile
        {
            FileName = p.FileName,
            Path = p.Path,
            SizeBytes = p.FileSizeBytes,
            LastModifiedUtc = p.LastModifiedUtc,
        }));
    }

    [HttpGet("OptOuts")]
    public ActionResult<IEnumerable<Guid>> ListOptOuts()
    {
        return Ok(_optOuts.List());
    }

    [HttpPost("OptOut/{itemId:guid}")]
    public ActionResult AddOptOut([FromRoute] Guid itemId)
    {
        _optOuts.Add(itemId);
        return NoContent();
    }

    [HttpDelete("OptOut/{itemId:guid}")]
    public ActionResult RemoveOptOut([FromRoute] Guid itemId)
    {
        _optOuts.Remove(itemId);
        return NoContent();
    }

    [HttpGet("PostRoll/Files")]
    public ActionResult<IEnumerable<DiscoveryFile>> ListPostRolls()
    {
        var cfg = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        var items = _postRoll.Discover(cfg);
        return Ok(items.Select(i => new DiscoveryFile
        {
            FileName = i.FileName,
            Path = i.Path,
            SizeBytes = i.FileSizeBytes,
            LastModifiedUtc = i.LastModifiedUtc,
            Tags = i.Tags,
            Weight = i.Weight,
            SourceFolder = i.SourceFolder,
        }).ToList());
    }

    [HttpPost("Loudness/Analyze")]
    public async Task<ActionResult<LoudnessReport>> AnalyzeLoudness()
    {
        var cfg = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        var items = _discovery.Discover(cfg);
        var results = new List<LoudnessAnalyzer.LoudnessResult>();
        foreach (var item in items)
        {
            var r = await _loudness.AnalyzeAsync(item.Path).ConfigureAwait(false);
            if (r is not null) results.Add(r);
        }
        return Ok(BuildLoudnessReport(results, cfg.LoudnessWarningThresholdDb));
    }

    [HttpGet("Loudness")]
    public ActionResult<LoudnessReport> GetLoudness()
    {
        var cfg = Plugin.Instance?.Configuration ?? new PluginConfiguration();
        var results = _loudness.Snapshot().ToList();
        return Ok(BuildLoudnessReport(results, cfg.LoudnessWarningThresholdDb));
    }

    private static LoudnessReport BuildLoudnessReport(List<LoudnessAnalyzer.LoudnessResult> results, double thresholdDb)
    {
        if (results.Count == 0) return new LoudnessReport();
        var meanBaseline = results.Select(r => r.MeanDb).Where(d => !double.IsNaN(d)).DefaultIfEmpty(0).Average();
        return new LoudnessReport
        {
            BaselineMeanDb = Math.Round(meanBaseline, 2),
            ThresholdDb = thresholdDb,
            Files = results.Select(r => new LoudnessFileEntry
            {
                FileName = r.FileName,
                MeanDb = Math.Round(r.MeanDb, 2),
                MaxDb = Math.Round(r.MaxDb, 2),
                DeviationFromBaselineDb = Math.Round(r.MeanDb - meanBaseline, 2),
                Flagged = Math.Abs(r.MeanDb - meanBaseline) > thresholdDb,
                AnalyzedUtc = r.AnalyzedUtc,
            }).OrderByDescending(f => Math.Abs(f.DeviationFromBaselineDb)).ToList(),
        };
    }

    public sealed class DiscoveryResult
    {
        public string FolderPath { get; set; } = string.Empty;
        public bool FolderExists { get; set; }
        public int Count { get; set; }
        public long TotalSizeBytes { get; set; }
        public List<string> Folders { get; set; } = new();
        public List<DiscoveryFile> Files { get; set; } = new();
    }

    public sealed class DiscoveryFile
    {
        public string FileName { get; set; } = string.Empty;
        public string Path { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public DateTime LastModifiedUtc { get; set; }
        public List<string> Tags { get; set; } = new();
        public double Weight { get; set; } = 1.0;
        public string? Rating { get; set; }
        public string SourceFolder { get; set; } = string.Empty;
    }

    public sealed class StatsResponse
    {
        public long TotalPlays { get; set; }
        public List<StatsFileEntry> Files { get; set; } = new();
        public List<StatsUserEntry> Users { get; set; } = new();
    }

    public sealed class StatsFileEntry
    {
        public string FileName { get; set; } = string.Empty;
        public long PlayCount { get; set; }
        public DateTime LastPlayedUtc { get; set; }
        public long SkipCount { get; set; }
        public double AvgSkipSeconds { get; set; }
        public double SkipRate { get; set; }
        /// <summary>When the clip appeared in the preroll folder (file time); null if it is gone.</summary>
        public DateTime? AddedUtc { get; set; }
        /// <summary>Plays per week since the clip was added.</summary>
        public double? PlaysPerWeek { get; set; }
        /// <summary>This clip's % of all prerolls played since it was added (from daily tracking); null until there's data.</summary>
        public double? SharePercent { get; set; }
        public long? ShareFilePlays { get; set; }
        public long? ShareAllPlays { get; set; }
        public DateTime? ShareSinceUtc { get; set; }
        /// <summary>The share each clip would get if picks were perfectly even across the current folder.</summary>
        public double FairSharePercent { get; set; }
    }

    public sealed class PreviewLink
    {
        public string Path { get; set; } = string.Empty;
        public long Exp { get; set; }
        public string Sig { get; set; } = string.Empty;
    }

    public sealed class StatsUserEntry
    {
        public Guid UserId { get; set; }
        public string UserName { get; set; } = string.Empty;
        public long PlayCount { get; set; }
    }

    public sealed class UserBrief
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    public sealed class LibraryBrief
    {
        public string Name { get; set; } = string.Empty;
    }

    public sealed class ValidationResult
    {
        public bool Ok { get; set; }
        public List<string> Problems { get; set; } = new();
    }

    public sealed class SkipReportRequest
    {
        public string FileName { get; set; } = string.Empty;
        public double SecondsBeforeSkip { get; set; }
    }

    public sealed class LoudnessReport
    {
        public double BaselineMeanDb { get; set; }
        public double ThresholdDb { get; set; }
        public List<LoudnessFileEntry> Files { get; set; } = new();
    }

    public sealed class LoudnessFileEntry
    {
        public string FileName { get; set; } = string.Empty;
        public double MeanDb { get; set; }
        public double MaxDb { get; set; }
        public double DeviationFromBaselineDb { get; set; }
        public bool Flagged { get; set; }
        public DateTime AnalyzedUtc { get; set; }
    }
}
