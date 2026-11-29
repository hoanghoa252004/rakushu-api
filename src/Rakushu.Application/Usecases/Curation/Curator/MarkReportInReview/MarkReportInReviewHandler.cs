using MediatR;
using Rakushu.Application.Abstractions.Infrastructure.Clock;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Curation.Report;
using Rakushu.Domain.Entities.Material.LearningUnit;
using Rakushu.Domain.Entities.Material.Transcript;
using Rakushu.Domain.Entities.Srs.BankQuestion;

namespace Rakushu.Application.Usecases.Curation.Curator.MarkReportInReview;

internal sealed class MarkReportInReviewHandler : IRequestHandler<MarkReportInReviewCommand, Result>
{
	private readonly IReportRepository _reportRepository;
	private readonly IBankQuestionRepository _bankQuestionRepository;
	private readonly ITranscriptRepository _transcriptRepository;
	private readonly ILearningUnitRepository _learningUnitRepository;
	private readonly ISystemClock _systemClock;
	private readonly IUnitOfWork _unitOfWork;

	public MarkReportInReviewHandler(
		IReportRepository reportRepository,
		IBankQuestionRepository bankQuestionRepository,
		ITranscriptRepository transcriptRepository,
		ILearningUnitRepository learningUnitRepository,
		ISystemClock systemClock,
		IUnitOfWork unitOfWork)
	{
		_reportRepository = reportRepository;
		_bankQuestionRepository = bankQuestionRepository;
		_transcriptRepository = transcriptRepository;
		_learningUnitRepository = learningUnitRepository;
		_systemClock = systemClock;
		_unitOfWork = unitOfWork;
	}

	public async Task<Result> Handle(
		MarkReportInReviewCommand request,
		CancellationToken cancellationToken)
	{
		return await _unitOfWork.ExecuteAsync(async () =>
		{
			var reportId = ReportId.From(request.ReportId);
			var report = await _reportRepository.GetByIdAsync(reportId, cancellationToken);
			if (report is null)
				return Result.Failure(ReportErrors.NotFound);

			if (report.Status != ReportStatus.Pending)
				return Result.Failure(ReportErrors.InvalidStatusTransition);

			var previousSnapshot = CurationContextHelper.DeserializeSnapshot(report.TargetSnapshot);
			var refreshedSnapshotJson = await CurationContextHelper.CaptureLiveTargetSnapshotAsync(
				report.TargetType,
				report.TargetId,
				report.Category,
				report.StartCharIndex,
				report.EndCharIndex,
				previousSnapshot,
				_bankQuestionRepository,
				_transcriptRepository,
				_learningUnitRepository,
				captureRemovedMarker: false,
				cancellationToken);

			report.MarkInReview(_systemClock.UtcNow, refreshedSnapshotJson);

			return Result.Success();
		}, cancellationToken);
	}
}
