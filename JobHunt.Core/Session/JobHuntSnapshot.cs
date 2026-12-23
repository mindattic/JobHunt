using JobHunt.Core.Applications;
using JobHunt.Core.Hunting;
using JobHunt.Core.Jobs;
using JobHunt.Core.Profile;

namespace JobHunt.Core.Session;

/// <summary>The parts of <see cref="JobHuntSnapshot"/> a <see cref="JobHuntSession.Changed"/> names.</summary>
public enum SessionSlice { Users, Profile, Boards, Search, Jobs, Applications, Settings, Hunt, Status }

/// <summary>Everything a JobHunt front door shows, for the active applicant. Each part is replaced
/// whole when it changes, and <see cref="JobHuntSession.Changed"/> names the part.</summary>
public sealed record JobHuntSnapshot(
    UsersSnapshot Users,
    ProfileSnapshot Profile,
    BoardStatusSnapshot Board,
    SearchSnapshot Search,
    JobsSnapshot Jobs,
    ApplicationsSnapshot Applications,
    SettingsSnapshot Settings,
    StatusSnapshot Status,
    HuntSnapshot Hunt)
{
    public static JobHuntSnapshot Empty { get; } = new(
        new UsersSnapshot(null, [], []),
        new ProfileSnapshot(null, new Dictionary<string, bool>(), []),
        new BoardStatusSnapshot("", null),
        new SearchSnapshot(null, null),
        new JobsSnapshot([]),
        new ApplicationsSnapshot([]),
        new SettingsSnapshot(new SettingsValues("", true, 0, true), []),
        new StatusSnapshot("", 0, true, false, false),
        new HuntSnapshot(false, null, null, null, null, false));
}

/// <summary>Every applicant: the live ones and the deleted ones Settings can restore.</summary>
public sealed record UsersSnapshot(int? ActiveId, IReadOnlyList<UserSummary> Users, IReadOnlyList<UserSummary> Deleted);

/// <summary>The active applicant's profile, which boards have a saved password, and every board.</summary>
public sealed record ProfileSnapshot(UserProfile? Profile, IReadOnlyDictionary<string, bool> PasswordSaved, IReadOnlyList<BoardInfo> Boards);

public sealed record BoardInfo(string Id, string Name, string SignInUrl);

/// <summary>Whether the board being shown is signed in (null until checked).</summary>
public sealed record BoardStatusSnapshot(string BoardId, bool? SignedIn);

/// <summary>The active applicant's job requirements and the board search each keyword runs.</summary>
public sealed record SearchSnapshot(SearchProfile? Search, IReadOnlyList<SearchPreview>? Preview);

public sealed record SearchPreview(string Term, string Url);

public sealed record JobsSnapshot(IReadOnlyList<JobCard> Jobs);

public sealed record ApplicationsSnapshot(IReadOnlyList<ApplicationEntry> Applications);

public sealed record ApplicationEntry(
    int Id, DateTimeOffset AppliedAt, bool IsDryRun, string Method, ApplicationOutcome Outcome, DateTimeOffset OutcomeUpdatedAt,
    ApplicationJob Job, IReadOnlyList<ApplicationEventEntry> Events, IReadOnlyList<string> RunLog,
    string ResumePath, string CoverLetterPath, bool ResumeExists, bool CoverLetterExists)
{
    public static ApplicationEntry From(JobApplication a) => new(
        a.Id, a.AppliedAt, a.IsDryRun, a.Method, a.Outcome, a.OutcomeUpdatedAt,
        new ApplicationJob(a.JobPosting.Title, a.JobPosting.Company, a.JobPosting.Url),
        a.Events.OrderBy(e => e.At).Select(e => new ApplicationEventEntry(e.At, e.Outcome, e.Source, e.Note)).ToList(),
        a.RunLog,
        a.ResumePath, a.CoverLetterPath,
        a.ResumePath.Length > 0 && File.Exists(a.ResumePath),
        a.CoverLetterPath.Length > 0 && File.Exists(a.CoverLetterPath));
}

public sealed record ApplicationJob(string Title, string Company, string Url);

public sealed record ApplicationEventEntry(DateTimeOffset At, ApplicationOutcome Outcome, OutcomeSource Source, string Note);

public sealed record SettingsSnapshot(SettingsValues Settings, IReadOnlyList<ProviderInfo> Providers);

public sealed record SettingsValues(string SelectedLlmProvider, bool DryRun, int DailyApplyCap, bool PreflightQuestionScan);

public sealed record ProviderInfo(string Id, string DisplayName, bool HasKey);

/// <summary>The command bar: the status line, the number of jobs selected to apply to, whether
/// applying is a dry run, whether a hunt holds the board view, and whether the hunt button
/// (Hunt now, or Stop hunt while hunting) can be pressed.</summary>
public sealed record StatusSnapshot(string Text, int SelectedCount, bool DryRun, bool Hunting, bool CanHunt);

/// <summary>The latest hunt report. A null <see cref="Message"/> keeps the last one shown;
/// <see cref="ShowBestFits"/> is set once, on the report that ends a hunt with new best fits.</summary>
public sealed record HuntSnapshot(bool Running, string? Message, int? Seen, int? New, int? Recommended, bool ShowBestFits);

/// <summary>What a best-fit card shows.</summary>
public sealed record JobCard(
    int Id, string Title, string Company, string Location, string Url, int? Score, JobStatus Status, bool SelectedForApply,
    WorkplaceType Workplace, EmploymentType EmploymentType, string Duration, string Salary,
    string PlainDescription, IReadOnlyList<string> Highlights, IReadOnlyList<string> RedFlags, IReadOnlyList<string> TechStack,
    IReadOnlyDictionary<string, string> Evidence, IReadOnlyList<ScoreComponent> Breakdown,
    string ResumePath, string CoverLetterPath, bool ResumeExists, bool CoverLetterExists,
    DateTimeOffset? PostedAt, int? ApplicantCount)
{
    public static JobCard From(JobPosting j) => new(
        j.Id, j.Title, j.Company, j.Location, j.Url, j.Score, j.Status, j.SelectedForApply,
        j.Workplace, j.EmploymentType,
        j.ContractDurationText.Length > 0 ? j.ContractDurationText : j.ContractMonths is { } m ? $"{m} months" : "",
        SalaryText(j),
        j.PlainDescription, j.Highlights, j.RedFlags, j.TechStack, j.Evidence, j.ScoreBreakdown,
        j.ResumePath, j.CoverLetterPath,
        j.ResumePath.Length > 0 && File.Exists(j.ResumePath),
        j.CoverLetterPath.Length > 0 && File.Exists(j.CoverLetterPath),
        j.PostedAt, j.ApplicantCount);

    private static string SalaryText(JobPosting j)
    {
        if (j.SalaryText.Length > 0) return j.SalaryText;
        if (j.SalaryMin is null && j.SalaryMax is null) return "";
        var unit = j.SalaryPeriod switch { PayPeriod.Hour => "/hr", PayPeriod.Day => "/day", PayPeriod.Week => "/wk", PayPeriod.Month => "/mo", _ => "/yr" };
        string Fmt(decimal? v) => v is null ? "?" : v >= 1000 ? $"${v / 1000:0.#}k" : $"${v:0}";
        return j.SalaryMin == j.SalaryMax || j.SalaryMin is null || j.SalaryMax is null
            ? Fmt(j.SalaryMax ?? j.SalaryMin) + unit
            : $"{Fmt(j.SalaryMin)}–{Fmt(j.SalaryMax)}{unit}";
    }
}
