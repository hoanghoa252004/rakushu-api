using MediatR;
using Rakushu.Application.Abstractions.Infrastructure.Clock;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Curation.IssueCategory;
using Rakushu.Domain.Entities.Curation.Report;
using Rakushu.Domain.Entities.Material.LearningUnit;
using Rakushu.Domain.Entities.Material.Transcript;
using Rakushu.Domain.Entities.Shadowing.ShadowingAssessment;
using Rakushu.Domain.Entities.Shadowing.ShadowingAttempt;
using Rakushu.Domain.Entities.Srs.BankQuestion;

namespace Rakushu.Application.Usecases.Curation.Curator.ResolveReport;

internal sealed class ResolveReportHandler : IRequestHandler<ResolveReportCommand, Result>
{
	private readonly IReportRepository _reportRepository;
	private readonly IIssueCategoryRepository _issueCategoryRepository;
	private readonly IShadowingAttemptRepository _shadowingAttemptRepository;
	private readonly IBankQuestionRepository _bankQuestionRepository;
	private readonly ILearningUnitRepository _learningUnitRepository;
	private readonly ITranscriptRepository _transcriptRepository;
	private readonly ISystemClock _systemClock;
	private readonly IUnitOfWork _unitOfWork;

	public ResolveReportHandler(
		IReportRepository reportRepository,
		IIssueCategoryRepository issueCategoryRepository,
		IShadowingAttemptRepository shadowingAttemptRepository,
		IBankQuestionRepository bankQuestionRepository,
		ILearningUnitRepository learningUnitRepository,
		ITranscriptRepository transcriptRepository,
		ISystemClock systemClock,
		IUnitOfWork unitOfWork)
	{
		_reportRepository = reportRepository;
		_issueCategoryRepository = issueCategoryRepository;
		_shadowingAttemptRepository = shadowingAttemptRepository;
		_bankQuestionRepository = bankQuestionRepository;
		_learningUnitRepository = learningUnitRepository;
		_transcriptRepository = transcriptRepository;
		_systemClock = systemClock;
		_unitOfWork = unitOfWork;
	}

	public async Task<Result> Handle(
		ResolveReportCommand request,
		CancellationToken cancellationToken)
	{
		return await _unitOfWork.ExecuteAsync(async () =>
		{
			var reportId = ReportId.From(request.ReportId);
			var report = await _reportRepository.GetByIdAsync(reportId, cancellationToken);
			if (report is null)
				return Result.Failure(ReportErrors.NotFound);

			if (report.Status == ReportStatus.Resolved)
				return Result.Failure(ReportErrors.AlreadyResolved);

			if (report.Status == ReportStatus.Dismissed)
				return Result.Failure(ReportErrors.AlreadyDismissed);

			if (report.TargetType == TargetType.ShadowingAttempt)
			{
				var assessments = await _shadowingAttemptRepository.GetAssessmentsWithDetailsAsync(
					ShadowingAttemptId.From(report.TargetId),
					cancellationToken);

				bool hasCuratorReevaluation = assessments.Any(a => a.Type == ShadowingAssessmentType.CuratorReevaluation);
				if (!hasCuratorReevaluation)
					return Result.Failure(ReportErrors.ShadowingReevaluationRequired);
			}

			var previousSnapshot = CurationContextHelper.DeserializeSnapshot(report.TargetSnapshot);
			var resolvedSnapshotJson = await CurationContextHelper.CaptureLiveTargetSnapshotAsync(
				report.TargetType,
				report.TargetId,
				report.Category,
				report.StartCharIndex,
				report.EndCharIndex,
				previousSnapshot,
				_bankQuestionRepository,
				_transcriptRepository,
				_learningUnitRepository,
				captureRemovedMarker: true,
				cancellationToken);

			var now = _systemClock.UtcNow;
			report.Resolve(request.CuratorNotes, now, resolvedSnapshotJson);

			var parsedResolvedSnapshot = CurationContextHelper.DeserializeSnapshot(resolvedSnapshotJson);
			if (parsedResolvedSnapshot is not null && parsedResolvedSnapshot.IsTargetRemoved != true)
			{
				var siblingPendingReports = await _reportRepository.GetPendingReportsByTargetAsync(
					report.TargetType,
					report.TargetId,
					report.Id,
					cancellationToken);

				foreach (var sibling in siblingPendingReports)
				{
					bool needsSiblingSpecificSnapshot =
						sibling.TargetType == TargetType.TranscriptSegment
						&& (string.Equals(sibling.Category, CurationContextHelper.OovCategory, StringComparison.OrdinalIgnoreCase)
							|| sibling.StartCharIndex != report.StartCharIndex
							|| sibling.EndCharIndex != report.EndCharIndex);

					string? siblingSnapshotJson = needsSiblingSpecificSnapshot
						? await CurationContextHelper.CaptureLiveTargetSnapshotAsync(
							sibling.TargetType,
							sibling.TargetId,
							sibling.Category,
							sibling.StartCharIndex,
							sibling.EndCharIndex,
							CurationContextHelper.DeserializeSnapshot(sibling.TargetSnapshot),
							_bankQuestionRepository,
							_transcriptRepository,
							_learningUnitRepository,
							captureRemovedMarker: false,
							cancellationToken)
						: resolvedSnapshotJson;

					sibling.RefreshTargetSnapshot(siblingSnapshotJson, now);
				}
			}

			var categoryAggregator = await _issueCategoryRepository.GetByTargetAndCategoryAsync(
				report.TargetType,
				report.TargetId,
				report.Category,
				report.StartCharIndex,
				report.EndCharIndex,
				cancellationToken);

			categoryAggregator?.ResetCount(now);

			return Result.Success();
		}, cancellationToken);
	}
}
