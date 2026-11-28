using Rakushu.Domain.Common;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Curation.Report.IssueDetail;

namespace Rakushu.Domain.Entities.Curation.Report;

public sealed class Report : AggregateRoot<ReportId>
{
	public TargetType TargetType { get; private set; }
	public Guid TargetId { get; private set; }
	public string Category { get; private set; } = null!;
	public ReportStatus Status { get; private set; } = ReportStatus.Pending;
	public string? CuratorNotes { get; private set; }
	public string? TargetSnapshot { get; private set; }
	public string? ResolvedSnapshot { get; private set; }
	public int? StartCharIndex { get; private set; }
	public int? EndCharIndex { get; private set; }
	public DateTimeOffset? ResolvedAt { get; private set; }
	public DateTimeOffset CreatedAt { get; private set; }
	public DateTimeOffset UpdatedAt { get; private set; }

	// NAVIGATION PROPERTIES
	private readonly List<IssueDetail.IssueDetail> _details = [];
	public IReadOnlyCollection<IssueDetail.IssueDetail> Details => _details.AsReadOnly();

	private Report() { }
	private Report(ReportId id) : base(id) { }

	public static Result<Report> Create(
		TargetType targetType,
		Guid targetId,
		string category,
		DateTimeOffset now,
		string? targetSnapshot = null,
		int? startCharIndex = null,
		int? endCharIndex = null)
	{
		var validation = Validate(targetId, category, startCharIndex, endCharIndex);
		if (validation.IsFailure)
			return Result.Failure<Report>(validation.Error);

		return Result.Success(new Report(ReportId.Create())
		{
			TargetType = targetType,
			TargetId = targetId,
			Category = category.Trim(),
			TargetSnapshot = string.IsNullOrWhiteSpace(targetSnapshot) ? null : targetSnapshot.Trim(),
			StartCharIndex = startCharIndex,
			EndCharIndex = endCharIndex,
			Status = ReportStatus.Pending,
			CreatedAt = now,
			UpdatedAt = now
		});
	}

	public void MarkInReview(DateTimeOffset now, string? refreshedTargetSnapshot = null)
	{
		Status = ReportStatus.InReview;
		if (!string.IsNullOrWhiteSpace(refreshedTargetSnapshot))
		{
			TargetSnapshot = refreshedTargetSnapshot.Trim();
		}

		UpdatedAt = now;
	}

	public void RefreshTargetSnapshot(string? refreshedTargetSnapshot, DateTimeOffset now)
	{
		if (Status != ReportStatus.Pending || string.IsNullOrWhiteSpace(refreshedTargetSnapshot))
		{
			return;
		}

		TargetSnapshot = refreshedTargetSnapshot.Trim();
		UpdatedAt = now;
	}

	public void Resolve(string curatorNotes, DateTimeOffset now, string? resolvedSnapshot = null)
	{
		Status = ReportStatus.Resolved;
		CuratorNotes = curatorNotes?.Trim();
		if (!string.IsNullOrWhiteSpace(resolvedSnapshot))
		{
			ResolvedSnapshot = resolvedSnapshot.Trim();
		}

		ResolvedAt = now;
		UpdatedAt = now;
	}

	public void Dismiss(string reason, DateTimeOffset now, string? resolvedSnapshot = null)
	{
		Status = ReportStatus.Dismissed;
		CuratorNotes = reason?.Trim();
		if (!string.IsNullOrWhiteSpace(resolvedSnapshot))
		{
			ResolvedSnapshot = resolvedSnapshot.Trim();
		}

		ResolvedAt = now;
		UpdatedAt = now;
	}

	private static Result Validate(
		Guid targetId,
		string category,
		int? startCharIndex,
		int? endCharIndex)
	{
		if (targetId == Guid.Empty)
			return Result.Failure(ReportErrors.InvalidTargetId);

		if (string.IsNullOrWhiteSpace(category))
			return Result.Failure(ReportErrors.EmptyCategory);

		if (startCharIndex.HasValue != endCharIndex.HasValue)
			return Result.Failure(ReportErrors.InvalidCharRange);

		if (startCharIndex.HasValue && endCharIndex.HasValue &&
			(startCharIndex.Value < 0 || endCharIndex.Value <= startCharIndex.Value))
			return Result.Failure(ReportErrors.InvalidCharRange);

		return Result.Success();
	}
}
