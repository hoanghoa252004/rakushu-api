using System.Text.Json;
using MediatR;
using Rakushu.Application.Abstractions.Infrastructure.Storage;
using Rakushu.Application.Abstractions.Persistence.Queries;
using Rakushu.Application.Usecases.Learning.Srs;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Curation.Report;
using Rakushu.Domain.Entities.Material.LearningUnit;
using Rakushu.Domain.Entities.Material.Transcript;
using Rakushu.Domain.Entities.Material.Transcript.TranscriptSegment;
using Rakushu.Domain.Entities.Shadowing.ShadowingAttempt;
using Rakushu.Domain.Entities.Srs.BankQuestion;

namespace Rakushu.Application.Usecases.Curation.Curator.GetReportDetail;

internal sealed class GetReportDetailHandler : IRequestHandler<GetReportDetailQuery, Result<CuratorReportDetailDto>>
{
	private readonly IReportRepository _reportRepository;
	private readonly IBankQuestionRepository _bankQuestionRepository;
	private readonly ILearningUnitRepository _learningUnitRepository;
	private readonly ITranscriptRepository _transcriptRepository;
	private readonly ILearnerAnalyticsQueryService _learnerAnalyticsQueryService;
	private readonly IStorageService _storageService;
	private readonly IQuestionMediaResolver _questionMediaResolver;

	public GetReportDetailHandler(
		IReportRepository reportRepository,
		IBankQuestionRepository bankQuestionRepository,
		ILearningUnitRepository learningUnitRepository,
		ITranscriptRepository transcriptRepository,
		ILearnerAnalyticsQueryService learnerAnalyticsQueryService,
		IStorageService storageService,
		IQuestionMediaResolver questionMediaResolver)
	{
		_reportRepository = reportRepository;
		_bankQuestionRepository = bankQuestionRepository;
		_learningUnitRepository = learningUnitRepository;
		_transcriptRepository = transcriptRepository;
		_learnerAnalyticsQueryService = learnerAnalyticsQueryService;
		_storageService = storageService;
		_questionMediaResolver = questionMediaResolver;
	}

	public async Task<Result<CuratorReportDetailDto>> Handle(
		GetReportDetailQuery request,
		CancellationToken cancellationToken)
	{
		var reportId = ReportId.From(request.ReportId);
		var report = await _reportRepository.GetByIdWithDetailsAsync(reportId, cancellationToken);
		if (report is null)
		{
			return Result.Failure<CuratorReportDetailDto>(ReportErrors.NotFound);
		}

		var feedbacks = report.Details.Select(d => new IssueFeedbackDto(
			d.UserId.Value,
			d.User?.FullName,
			d.LearnerFeedback,
			d.CreatedAt)).ToList();

		BankQuestionContextDto? questionContext = null;
		VideoLearningUnitContextDto? videoContext = null;
		ShadowingAttemptContextDto? shadowingContext = null;

		bool isFinalized = report.Status is ReportStatus.Resolved or ReportStatus.Dismissed;
		var resolvedSnapshot = isFinalized
			? CurationContextHelper.DeserializeSnapshot(report.ResolvedSnapshot)
			: null;

		try
		{
			if (report.TargetType == TargetType.BankQuestion)
			{
				if (resolvedSnapshot is not null)
				{
					questionContext = CurationContextHelper.BuildFrozenBankQuestionContext(
						report.TargetId,
						resolvedSnapshot,
						report.ResolvedAt ?? report.UpdatedAt);

					if (questionContext is not null
						&& string.IsNullOrWhiteSpace(questionContext.MediaUrl)
						&& QuestionMediaHelper.IsMediaQuestionType(questionContext.QuestionTypeCode))
					{
						var resolvedSnapMedia = await _questionMediaResolver.ResolveSingleAsync(
							new QuestionMediaResolveItem(
								questionContext.QuestionId,
								questionContext.QuestionTypeCode,
								questionContext.MediaMetadata,
								TargetWord: questionContext.TargetExpression,
								Reading: questionContext.TargetReading),
							cancellationToken);
						var snapMetaJson = resolvedSnapMedia.MediaMetadata is not null
							? JsonSerializer.Serialize(resolvedSnapMedia.MediaMetadata, new JsonSerializerOptions(JsonSerializerDefaults.Web))
							: questionContext.MediaMetadata;

						questionContext = questionContext with
						{
							MediaType = resolvedSnapMedia.MediaType,
							MediaUrl = resolvedSnapMedia.MediaUrl,
							MediaMetadata = snapMetaJson
						};
					}
				}
				else
				{
					var q = await _bankQuestionRepository.GetByIdWithDetailsAsync(
						BankQuestionId.From(report.TargetId), cancellationToken);
					if (q is not null)
					{
						var resolvedMedia = await _questionMediaResolver.ResolveSingleAsync(
							new QuestionMediaResolveItem(
								q.Id.Value,
								q.QuestionType?.Code,
								q.MediaMetadata,
								q.KnowledgeMeaningId.Value,
								q.KnowledgeMeaning?.KnowledgeUnit?.Expression,
								q.KnowledgeMeaning?.KnowledgeUnit?.Reading),
							cancellationToken);
						var resolvedMetaJson = resolvedMedia.MediaMetadata is not null
							? JsonSerializer.Serialize(resolvedMedia.MediaMetadata, new JsonSerializerOptions(JsonSerializerDefaults.Web))
							: QuestionMediaHelper.NormalizeMediaMetadataJson(q.MediaMetadata);

						questionContext = new BankQuestionContextDto(
							q.Id.Value,
							q.Question,
							q.QuestionType?.Code ?? "SINGLE_CHOICE",
							q.Answers,
							q.CorrectAnswer,
							q.Explanation,
							q.KnowledgeMeaning?.KnowledgeUnit?.Expression,
							q.KnowledgeMeaning?.KnowledgeUnit?.Reading,
							q.KnowledgeMeaning?.Meaning,
							q.IsActive,
							resolvedMedia.MediaType,
							resolvedMedia.MediaUrl,
							resolvedMetaJson,
							q.UpdatedAt);
					}
				}
			}
			else if (report.TargetType == TargetType.TranscriptSegment)
			{
				var segment = await _transcriptRepository.GetSegmentWithCurationContextByIdAsync(
					TranscriptSegmentId.From(report.TargetId), cancellationToken);

				if (resolvedSnapshot is not null)
				{
					if (resolvedSnapshot.IsTargetRemoved != true)
					{
						var video = segment?.Transcript?.Video;
						double durationSecs = video?.Duration.TotalSeconds ?? 0;
						var (videoUrl, thumbnailUrl) = await CurationContextHelper.ResolveVideoMediaUrlsAsync(
							video,
							_storageService,
							includeThumbnail: true,
							cancellationToken);

						var liveSpeaker = segment?.TranscriptSpeaker?.Speaker;
						var speakerAvatarUrl = resolvedSnapshot.SpeakerId.HasValue
							&& segment?.TranscriptSpeaker?.SpeakerId?.Value == resolvedSnapshot.SpeakerId.Value
							? await CurationContextHelper.ResolveSpeakerAvatarUrlAsync(
								liveSpeaker?.AvatarKey,
								_storageService,
								cancellationToken)
							: null;

						videoContext = CurationContextHelper.BuildFrozenVideoContext(
							report.TargetType,
							report.TargetId,
							resolvedSnapshot,
							videoUrl,
							thumbnailUrl,
							durationSecs,
							speakerAvatarUrl);
					}
				}
				else if (segment is not null)
				{
					var video = segment.Transcript?.Video;
					double startTimeSecs = segment.StartTime.TotalSeconds;
					double endTimeSecs = segment.EndTime.TotalSeconds;
					double durationSecs = video?.Duration.TotalSeconds ?? 0;

					var (videoUrl, thumbnailUrl) = await CurationContextHelper.ResolveVideoMediaUrlsAsync(
						video,
						_storageService,
						includeThumbnail: true,
						cancellationToken);

					var oovText = CurationContextHelper.ExtractOovText(
						segment.Text,
						report.StartCharIndex,
						report.EndCharIndex);

					var isOovReport = string.Equals(report.Category, CurationContextHelper.OovCategory, StringComparison.OrdinalIgnoreCase);
					var matchedOovUnit = isOovReport
						? CurationContextHelper.FindMatchingLearningUnitForOov(
							segment,
							report.StartCharIndex,
							report.EndCharIndex,
							oovText)
						: null;

					var transcriptSpeaker = segment.TranscriptSpeaker;
					var speaker = transcriptSpeaker?.Speaker;
					var speakerAvatarUrl = await CurationContextHelper.ResolveSpeakerAvatarUrlAsync(
						speaker?.AvatarKey,
						_storageService,
						cancellationToken);

					videoContext = new VideoLearningUnitContextDto(
						matchedOovUnit?.Id.Value,
						video?.Id.Value ?? Guid.Empty,
						video?.Title ?? "Video bài học",
						videoUrl,
						thumbnailUrl,
						durationSecs,
						CurationContextHelper.FormatTimestamp(durationSecs),
						startTimeSecs,
						endTimeSecs,
						startTimeSecs,
						CurationContextHelper.FormatTimestamp(startTimeSecs),
						segment.Text ?? string.Empty,
						segment.Subtitle?.Text,
						oovText,
						report.StartCharIndex ?? 0,
						report.EndCharIndex ?? 0,
						matchedOovUnit?.KnowledgeMeaning?.KnowledgeUnit?.Expression,
						matchedOovUnit?.KnowledgeMeaning?.Meaning,
						matchedOovUnit?.KnowledgeMeaning?.KnowledgeUnit?.Reading,
						video?.SourceType.ToString(),
						TranscriptSpeakerId: segment.TranscriptSpeakerId?.Value,
						SpeakerId: transcriptSpeaker?.SpeakerId?.Value,
						SpeakerLabel: transcriptSpeaker?.Label,
						SpeakerName: speaker?.Name,
						SpeakerJapaneseName: speaker?.JapaneseName,
						SpeakerThemeColor: speaker?.ThemeColor,
						SpeakerAvatarUrl: speakerAvatarUrl);
				}
			}
			else if (report.TargetType == TargetType.LearningUnit)
			{
				var (unit, _) = await _learningUnitRepository.GetCurationContextByIdAsync(
					LearningUnitId.From(report.TargetId), cancellationToken);

				if (resolvedSnapshot is not null)
				{
					if (resolvedSnapshot.IsTargetRemoved != true)
					{
						var video = unit?.TranscriptSegment?.Transcript?.Video;
						double durationSecs = video?.Duration.TotalSeconds ?? 0;
						var (videoUrl, thumbnailUrl) = await CurationContextHelper.ResolveVideoMediaUrlsAsync(
							video,
							_storageService,
							includeThumbnail: true,
							cancellationToken);

						videoContext = CurationContextHelper.BuildFrozenVideoContext(
							report.TargetType,
							report.TargetId,
							resolvedSnapshot,
							videoUrl,
							thumbnailUrl,
							durationSecs,
							speakerAvatarUrl: null);
					}
				}
				else if (unit is not null)
				{
					var segment = unit.TranscriptSegment;
					var video = segment?.Transcript?.Video;
					double startTimeSecs = segment?.StartTime.TotalSeconds ?? 0;
					double endTimeSecs = segment?.EndTime.TotalSeconds ?? 0;
					double durationSecs = video?.Duration.TotalSeconds ?? 0;

					var (videoUrl, thumbnailUrl) = await CurationContextHelper.ResolveVideoMediaUrlsAsync(
						video,
						_storageService,
						includeThumbnail: true,
						cancellationToken);

					var targetToken = unit.KnowledgeMeaning?.KnowledgeUnit?.Expression;

					videoContext = new VideoLearningUnitContextDto(
						unit.Id.Value,
						video?.Id.Value ?? Guid.Empty,
						video?.Title ?? "Video bài học",
						videoUrl,
						thumbnailUrl,
						durationSecs,
						CurationContextHelper.FormatTimestamp(durationSecs),
						startTimeSecs,
						endTimeSecs,
						startTimeSecs,
						CurationContextHelper.FormatTimestamp(startTimeSecs),
						segment?.Text ?? string.Empty,
						segment?.Subtitle?.Text,
						targetToken,
						unit.StartTokenIndex,
						unit.EndTokenIndex,
						targetToken,
						unit.KnowledgeMeaning?.Meaning,
						unit.KnowledgeMeaning?.KnowledgeUnit?.Reading,
						video?.SourceType.ToString());
				}
			}
			else if (report.TargetType == TargetType.ShadowingAttempt)
			{
				var attemptCtx = await _learnerAnalyticsQueryService.GetAttemptAssessmentsContextAsync(
					ShadowingAttemptId.From(report.TargetId), cancellationToken);
				if (attemptCtx is not null)
				{
					shadowingContext = CurationContextHelper.BuildShadowingAttemptContext(attemptCtx);
				}
			}
		}
		catch
		{
			// Non-critical: Context enrichment failure should not block fetching the report ticket
		}

		var context = (questionContext is not null || videoContext is not null || shadowingContext is not null)
			? new ReportTargetContextDto(questionContext, videoContext, shadowingContext)
			: null;

		var reportedSnapshot = CurationContextHelper.ResolveCanonicalSnapshot(report);

		int? startCharIndex = report.StartCharIndex ?? reportedSnapshot?.StartCharIndex;
		int? endCharIndex = report.EndCharIndex ?? reportedSnapshot?.EndCharIndex;
		string? selectedOovText =
			reportedSnapshot?.SelectedOovText
			?? CurationContextHelper.ExtractOovText(
				videoContext?.OriginalSentenceJp ?? reportedSnapshot?.OriginalSentenceJp,
				startCharIndex,
				endCharIndex);
		string? videoSourceType = videoContext?.VideoSourceType ?? reportedSnapshot?.VideoSourceType;

		var dto = new CuratorReportDetailDto(
			report.Id.Value,
			report.TargetType.ToString(),
			report.TargetId,
			report.Category,
			report.Status.ToString(),
			report.CuratorNotes,
			report.CreatedAt,
			report.ResolvedAt,
			feedbacks,
			context,
			reportedSnapshot,
			startCharIndex,
			endCharIndex,
			selectedOovText,
			videoSourceType,
			resolvedSnapshot);

		return Result.Success(dto);
	}
}
