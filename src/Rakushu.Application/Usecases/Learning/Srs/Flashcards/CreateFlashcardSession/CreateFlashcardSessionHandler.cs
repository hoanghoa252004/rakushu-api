using MediatR;
using Rakushu.Application.Abstractions.Infrastructure.Authentication;
using Rakushu.Application.Abstractions.Infrastructure.Clock;
using Rakushu.Application.Abstractions.Infrastructure.Configuration;
using Rakushu.Application.Usecases.Learning.Srs.Flashcards.SubmitFlashcardSession;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Common.Errors;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Identity.User;
using Rakushu.Domain.Entities.Learning.LearnerVideoProgress;
using Rakushu.Domain.Entities.Material.LearningUnit;
using Rakushu.Domain.Entities.Srs.FlashcardSession;
using Rakushu.Domain.Entities.Srs.FlashcardSession.FlashcardSessionCard;
using Rakushu.Domain.Entities.Srs.SavedItem;

namespace Rakushu.Application.Usecases.Learning.Srs.Flashcards.CreateFlashcardSession;

internal sealed class CreateFlashcardSessionHandler : IRequestHandler<CreateFlashcardSessionCommand, Result<CreateFlashcardSessionResultDto>>
{
	private readonly IFlashcardSessionRepository _flashcardSessionRepository;
	private readonly ISavedItemRepository _savedItemRepository;
	private readonly ILearningUnitRepository _learningUnitRepository;
	private readonly ILearnerVideoProgressRepository _learnerVideoProgressRepository;
	private readonly ILearnerListeningFilter _learnerListeningFilter;
	private readonly IFlashcardSrsService _flashcardSrsService;
	private readonly ICurrentUserContext _currentUserContext;
	private readonly ISystemClock _systemClock;
	private readonly IUnitOfWork _unitOfWork;
	private readonly ISystemConfigurationProvider? _configurationProvider;

	public CreateFlashcardSessionHandler(
		IFlashcardSessionRepository flashcardSessionRepository,
		ISavedItemRepository savedItemRepository,
		ILearningUnitRepository learningUnitRepository,
		ILearnerVideoProgressRepository learnerVideoProgressRepository,
		ILearnerListeningFilter learnerListeningFilter,
		IFlashcardSrsService flashcardSrsService,
		ICurrentUserContext currentUserContext,
		ISystemClock systemClock,
		IUnitOfWork unitOfWork,
		ISystemConfigurationProvider? configurationProvider = null)
	{
		_flashcardSessionRepository = flashcardSessionRepository;
		_savedItemRepository = savedItemRepository;
		_learningUnitRepository = learningUnitRepository;
		_learnerVideoProgressRepository = learnerVideoProgressRepository;
		_learnerListeningFilter = learnerListeningFilter;
		_flashcardSrsService = flashcardSrsService;
		_currentUserContext = currentUserContext;
		_systemClock = systemClock;
		_unitOfWork = unitOfWork;
		_configurationProvider = configurationProvider;
	}

	public async Task<Result<CreateFlashcardSessionResultDto>> Handle(
		CreateFlashcardSessionCommand request,
		CancellationToken cancellationToken)
	{
		var userId = _currentUserContext.UserId;
		if (userId is null)
			return Result.Failure<CreateFlashcardSessionResultDto>(UserErrors.NotFound);

		return await _unitOfWork.ExecuteAsync(async () =>
		{
			var now = _systemClock.UtcNow;

			// Check for active session
			var activeSession = await _flashcardSessionRepository.GetActiveSessionByUserAsync(userId, cancellationToken);
			if (activeSession is not null)
			{
				if (activeSession.IsExpired(now))
				{
					activeSession.Expire(now);
					if (activeSession.HasAnyReviewedItems)
					{
						await _flashcardSrsService.ApplySrsUpdatesAsync(activeSession, now, cancellationToken);
					}
					_flashcardSessionRepository.Update(activeSession);
				}
				else if (request.DiscardActive)
				{
					var cancelResult = activeSession.Cancel(now);
					if (cancelResult.IsFailure)
						return Result.Failure<CreateFlashcardSessionResultDto>(cancelResult.Error);

					_flashcardSessionRepository.Update(activeSession);
				}
				else
				{
					return Result.Failure<CreateFlashcardSessionResultDto>(FlashcardSessionErrors.ActiveSessionInProgressWithId(activeSession.Id.Value));
				}
			}

			// Validate input items
			var distinctItemIds = request.ItemIds.Distinct().Select(SavedItemId.From).ToList();
			if (distinctItemIds.Count == 0)
			{
				return Result.Failure<CreateFlashcardSessionResultDto>(FlashcardSessionErrors.EmptyItems);
			}

			// Retrieve saved items with schedules
			var savedItems = await _savedItemRepository.GetByIdsWithScheduleAsync(distinctItemIds, userId, cancellationToken);

			// Filter eligible items (active)
			var eligibleItems = savedItems
				.Where(item => item.IsActive)
				.ToList();

			if (eligibleItems.Count == 0)
			{
				return Result.Failure<CreateFlashcardSessionResultDto>(FlashcardSessionErrors.EmptyItems);
			}

			var inactiveItems = eligibleItems
				.Where(item => item.IsRevoked || !item.IsKnowledgeUnitActive)
				.ToList();

			if (inactiveItems.Count > 0)
			{
				return Result.Failure<CreateFlashcardSessionResultDto>(
					FlashcardSessionErrors.InactiveKnowledgeUnits(inactiveItems.Select(item => item.Expression)));
			}

			var limits = await SrsOperationalPolicy.GetLimitsAsync(_configurationProvider, cancellationToken);
			if (limits.MaxItemsPerSession > 0 && eligibleItems.Count > limits.MaxItemsPerSession)
			{
				return Result.Failure<CreateFlashcardSessionResultDto>(
					FlashcardSessionErrors.MaxItemsPerSessionExceeded(limits.MaxItemsPerSession, eligibleItems.Count));
			}

			var (todayStartUtc, _) = SrsOperationalPolicy.GetLocalTodayUtcBounds(now, request.TimeZone);
			var totalEligibleOverdue = await _savedItemRepository.CountEligibleOverdueItemsAsync(
				userId,
				todayStartUtc,
				cancellationToken);
			var requiredOverdueCount = SrsOperationalPolicy.CalculateMandatoryOverdueCount(
				limits.MaxItemsPerSession,
				totalEligibleOverdue);
			if (requiredOverdueCount > 0)
			{
				var requiredOverdueItems = await _savedItemRepository.GetDueItemsAsync(
					userId,
					todayStartUtc.AddTicks(-1),
					requiredOverdueCount,
					cancellationToken);
				var missingRequiredIds = SrsOperationalPolicy.GetMissingMandatoryOverdueItemIds(
					eligibleItems.Select(item => item.Id.Value),
					requiredOverdueItems.Select(item => item.Id.Value));
				if (missingRequiredIds.Count > 0)
				{
					return Result.Failure<CreateFlashcardSessionResultDto>(
						FlashcardSessionErrors.OverdueItemsRequired(requiredOverdueItems.Count, missingRequiredIds.Count, totalEligibleOverdue));
				}
			}

			var meaningGuids = eligibleItems
				.Select(item => item.KnowledgeMeaningId.Value)
				.Distinct()
				.ToList();

			var listenedSegmentIdsByMeaning = await SnapshotListenedSegmentIdsByMeaningAsync(
				userId,
				meaningGuids,
				cancellationToken);

			var itemsWithVideoContext = new List<Rakushu.Domain.Entities.Srs.SavedItem.SavedItem>();
			var skippedItems = new List<SkippedItemDto>();
			foreach (var item in eligibleItems)
			{
				if (listenedSegmentIdsByMeaning.TryGetValue(item.KnowledgeMeaningId.Value, out var segIds)
					&& segIds.Count > 0)
				{
					itemsWithVideoContext.Add(item);
				}
				else
				{
					skippedItems.Add(new SkippedItemDto(item.Expression, item.Reading));
				}
			}

			if (itemsWithVideoContext.Count == 0)
			{
				return Result.Failure<CreateFlashcardSessionResultDto>(FlashcardSessionErrors.NoListenedVideoContext);
			}

			// Create Flashcard Session Aggregate
			var sessionResult = FlashcardSession.Create(userId, now);
			if (sessionResult.IsFailure)
				return Result.Failure<CreateFlashcardSessionResultDto>(sessionResult.Error);

			var session = sessionResult.Value;

			// Add cards (with segmentIds frozen at session creation time)
			foreach (var savedItem in itemsWithVideoContext)
			{
				var listenedSegIds = listenedSegmentIdsByMeaning[savedItem.KnowledgeMeaningId.Value];
				var segmentIdsJson = FlashcardSessionCard.SerializeSegmentIds(listenedSegIds);
				session.AddCard(FlashcardSessionCard.Create(session.Id, savedItem.Id, segmentIdsJson));
			}

			_flashcardSessionRepository.Add(session);

			return Result.Success(new CreateFlashcardSessionResultDto(session.Id.Value, skippedItems));
		}, cancellationToken);
	}

	private async Task<Dictionary<Guid, List<Guid>>> SnapshotListenedSegmentIdsByMeaningAsync(
		UserId userId,
		IReadOnlyCollection<Guid> meaningGuids,
		CancellationToken cancellationToken)
	{
		var result = new Dictionary<Guid, List<Guid>>();
		if (meaningGuids.Count == 0)
		{
			return result;
		}

		var watchedByVideo = await _learnerVideoProgressRepository.GetWatchedVideoProgressMapByUserAsync(
			userId,
			cancellationToken);

		if (watchedByVideo.Count == 0)
		{
			return result;
		}

		var rawContexts = await _learningUnitRepository.GetMediaContextsByMeaningIdsAndVideoIdsAsync(
			meaningGuids,
			watchedByVideo.Keys.ToList(),
			cancellationToken);

		foreach (var kvp in rawContexts)
		{
			var seenSegIds = new HashSet<Guid>();
			var segIds = new List<Guid>();
			foreach (var mc in kvp.Value)
			{
				if (mc.TranscriptSegmentId is not Guid segId || segId == Guid.Empty)
				{
					continue;
				}

				if (!_learnerListeningFilter.HasListenedSegment(watchedByVideo, mc.VideoId, mc.StartTime, mc.EndTime))
				{
					continue;
				}

				if (seenSegIds.Add(segId))
				{
					segIds.Add(segId);
				}
			}

			if (segIds.Count > 0)
			{
				result[kvp.Key] = segIds;
			}
		}

		return result;
	}
}
