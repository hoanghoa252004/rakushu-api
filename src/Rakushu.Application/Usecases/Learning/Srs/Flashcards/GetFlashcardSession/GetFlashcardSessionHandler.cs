using MediatR;
using Rakushu.Application.Abstractions.Infrastructure.Authentication;
using Rakushu.Application.Abstractions.Infrastructure.Clock;
using Rakushu.Application.Abstractions.Infrastructure.Storage;
using Rakushu.Application.Usecases.Learning.Srs.Flashcards.SubmitFlashcardSession;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Common.Errors;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Identity.User;
using Rakushu.Domain.Entities.Learning.LearnerVideoProgress;
using Rakushu.Domain.Entities.Material.LearningUnit;
using Rakushu.Domain.Entities.Srs.FlashcardSession;

namespace Rakushu.Application.Usecases.Learning.Srs.Flashcards.GetFlashcardSession;

internal sealed class GetFlashcardSessionHandler : IRequestHandler<GetFlashcardSessionQuery, Result<FlashcardSessionDetailDto>>
{
	private readonly IFlashcardSessionRepository _flashcardSessionRepository;
	private readonly ILearningUnitRepository _learningUnitRepository;
	private readonly ILearnerVideoProgressRepository _learnerVideoProgressRepository;
	private readonly ILearnerListeningFilter _learnerListeningFilter;
	private readonly IFlashcardSrsService _flashcardSrsService;
	private readonly IStorageService _storageService;
	private readonly ICurrentUserContext _currentUserContext;
	private readonly ISystemClock _systemClock;
	private readonly IUnitOfWork _unitOfWork;

	public GetFlashcardSessionHandler(
		IFlashcardSessionRepository flashcardSessionRepository,
		ILearningUnitRepository learningUnitRepository,
		ILearnerVideoProgressRepository learnerVideoProgressRepository,
		ILearnerListeningFilter learnerListeningFilter,
		IFlashcardSrsService flashcardSrsService,
		IStorageService storageService,
		ICurrentUserContext currentUserContext,
		ISystemClock systemClock,
		IUnitOfWork unitOfWork)
	{
		_flashcardSessionRepository = flashcardSessionRepository;
		_learningUnitRepository = learningUnitRepository;
		_learnerVideoProgressRepository = learnerVideoProgressRepository;
		_learnerListeningFilter = learnerListeningFilter;
		_flashcardSrsService = flashcardSrsService;
		_storageService = storageService;
		_currentUserContext = currentUserContext;
		_systemClock = systemClock;
		_unitOfWork = unitOfWork;
	}

	public async Task<Result<FlashcardSessionDetailDto>> Handle(
		GetFlashcardSessionQuery request,
		CancellationToken cancellationToken)
	{
		var userId = _currentUserContext.UserId;
		if (userId is null)
			return Result.Failure<FlashcardSessionDetailDto>(UserErrors.NotFound);

		var session = await _flashcardSessionRepository.GetByIdWithItemsAsync(
			FlashcardSessionId.From(request.SessionId),
			cancellationToken);

		if (session is null)
			return Result.Failure<FlashcardSessionDetailDto>(FlashcardSessionErrors.NotFound);

		if (session.UserId != userId)
			return Result.Failure<FlashcardSessionDetailDto>(FlashcardSessionErrors.NotFound);

		var now = _systemClock.UtcNow;
		if (session.IsExpired(now))
		{
			session.Expire(now);
			if (session.HasAnyReviewedItems)
			{
				await _flashcardSrsService.ApplySrsUpdatesAsync(session, now, cancellationToken);
			}
			_flashcardSessionRepository.Update(session);
			await _unitOfWork.SaveChangesAsync(cancellationToken);
		}

		var activeCards = session.Cards
			.Where(c => c.SavedItem is not null)
			.ToList();

		var contextsBySavedItem = await ResolveCardMediaContextsAsync(
			userId,
			activeCards,
			cancellationToken);

		var presignedUrlCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		var itemDtos = new List<FlashcardItemDto>(activeCards.Count);

		foreach (var card in activeCards)
		{
			var savedItem = card.SavedItem;
			var reviewedItem = session.Items.FirstOrDefault(i => i.SavedItemId == card.SavedItemId);

			var videoContextDtos = new List<FlashcardMediaContextDto>();
			if (contextsBySavedItem.TryGetValue(savedItem.Id.Value, out var mediaList))
			{
				foreach (var media in mediaList)
				{
					string? videoUrl = null;
					if (!string.IsNullOrWhiteSpace(media.StorageKey))
					{
						if (presignedUrlCache.TryGetValue(media.StorageKey, out var cachedUrl))
						{
							videoUrl = cachedUrl;
						}
						else
						{
							try
							{
								videoUrl = await _storageService.CreatePresignedReadUrlAsync(media.StorageKey, cancellationToken);
								presignedUrlCache[media.StorageKey] = videoUrl;
							}
							catch
							{
								videoUrl = media.SourceUrl;
							}
						}
					}
					else if (!string.IsNullOrWhiteSpace(media.SourceUrl))
					{
						videoUrl = media.SourceUrl;
					}

					videoContextDtos.Add(new FlashcardMediaContextDto(
						media.LearningUnitId ?? Guid.Empty,
						media.VideoTitle,
						videoUrl,
						media.StartTime,
						media.EndTime,
						media.OriginalSentence,
						media.TranslatedSentence,
						media.StartTokenIndex,
						media.EndTokenIndex,
						media.VideoId,
						media.TranscriptSegmentId));
				}
			}

			itemDtos.Add(new FlashcardItemDto(
				reviewedItem?.Id.Value,
				savedItem.Id.Value,
				savedItem.Expression,
				savedItem.Reading,
				savedItem.Meaning,
				reviewedItem?.Rating.ToString(),
				reviewedItem?.ReviewedAt,
				videoContextDtos));
		}

		return Result.Success(new FlashcardSessionDetailDto(
			session.Id.Value,
			session.Status.ToString(),
			session.CreatedAt,
			session.ExpiresAt,
			session.CompletedAt,
			session.Cards.Count,
			itemDtos));
	}

	private async Task<Dictionary<Guid, List<LearningUnitMediaContext>>> ResolveCardMediaContextsAsync(
		UserId userId,
		IReadOnlyList<Domain.Entities.Srs.FlashcardSession.FlashcardSessionCard.FlashcardSessionCard> activeCards,
		CancellationToken cancellationToken)
	{
		var contextsBySavedItem = new Dictionary<Guid, List<LearningUnitMediaContext>>(activeCards.Count);
		if (activeCards.Count == 0)
		{
			return contextsBySavedItem;
		}

		var snapshottedCards = new List<Domain.Entities.Srs.FlashcardSession.FlashcardSessionCard.FlashcardSessionCard>();
		var legacyCards = new List<Domain.Entities.Srs.FlashcardSession.FlashcardSessionCard.FlashcardSessionCard>();

		foreach (var card in activeCards)
		{
			if (card.HasSegmentSnapshot)
			{
				snapshottedCards.Add(card);
			}
			else
			{
				legacyCards.Add(card);
			}
		}

		if (snapshottedCards.Count > 0)
		{
			var snapshotIdsBySavedItem = new Dictionary<Guid, IReadOnlyList<Guid>>(snapshottedCards.Count);
			var snapshotMeaningGuids = new HashSet<Guid>();
			var allSnapshotSegmentIds = new HashSet<Guid>();

			foreach (var card in snapshottedCards)
			{
				var segIds = card.GetSnapshotSegmentIds();
				snapshotIdsBySavedItem[card.SavedItemId.Value] = segIds;
				if (segIds.Count == 0)
				{
					continue;
				}

				snapshotMeaningGuids.Add(card.SavedItem.KnowledgeMeaningId.Value);
				foreach (var segId in segIds)
				{
					allSnapshotSegmentIds.Add(segId);
				}
			}

			if (allSnapshotSegmentIds.Count > 0)
			{
				var rawSnapshotContexts = await _learningUnitRepository.GetMediaContextsByMeaningIdsAndSegmentIdsAsync(
					snapshotMeaningGuids.ToList(),
					allSnapshotSegmentIds.ToList(),
					cancellationToken);

				foreach (var card in snapshottedCards)
				{
					var snapshotSegIds = snapshotIdsBySavedItem[card.SavedItemId.Value];
					if (snapshotSegIds.Count == 0
						|| !rawSnapshotContexts.TryGetValue(card.SavedItem.KnowledgeMeaningId.Value, out var contextsForMeaning))
					{
						continue;
					}

					var bySegmentId = new Dictionary<Guid, LearningUnitMediaContext>();
					foreach (var mc in contextsForMeaning)
					{
						if (mc.TranscriptSegmentId is Guid segId && segId != Guid.Empty && !bySegmentId.ContainsKey(segId))
						{
							bySegmentId[segId] = mc;
						}
					}

					var resolved = new List<LearningUnitMediaContext>(snapshotSegIds.Count);
					foreach (var segId in snapshotSegIds)
					{
						if (bySegmentId.TryGetValue(segId, out var mc))
						{
							resolved.Add(mc);
						}
					}

					if (resolved.Count > 0)
					{
						contextsBySavedItem[card.SavedItemId.Value] = resolved;
					}
				}
			}
		}

		if (legacyCards.Count > 0)
		{
			var legacyMeaningGuids = legacyCards
				.Select(c => c.SavedItem.KnowledgeMeaningId.Value)
				.Distinct()
				.ToList();

			var watchedByVideo = await _learnerVideoProgressRepository.GetWatchedVideoProgressMapByUserAsync(
				userId,
				cancellationToken);

			if (watchedByVideo.Count > 0 && legacyMeaningGuids.Count > 0)
			{
				var rawLegacyContexts = await _learningUnitRepository.GetMediaContextsByMeaningIdsAndVideoIdsAsync(
					legacyMeaningGuids,
					watchedByVideo.Keys.ToList(),
					cancellationToken);

				var legacyByMeaning = new Dictionary<Guid, List<LearningUnitMediaContext>>();
				foreach (var kvp in rawLegacyContexts)
				{
					var seenSegments = new HashSet<Guid>();
					var listenedList = new List<LearningUnitMediaContext>();
					foreach (var mc in kvp.Value)
					{
						if (!_learnerListeningFilter.HasListenedSegment(watchedByVideo, mc.VideoId, mc.StartTime, mc.EndTime))
						{
							continue;
						}

						var dedupKey = mc.TranscriptSegmentId ?? mc.LearningUnitId ?? Guid.Empty;
						if (dedupKey != Guid.Empty && !seenSegments.Add(dedupKey))
						{
							continue;
						}

						listenedList.Add(mc);
					}

					if (listenedList.Count > 0)
					{
						legacyByMeaning[kvp.Key] = listenedList;
					}
				}

				foreach (var card in legacyCards)
				{
					if (legacyByMeaning.TryGetValue(card.SavedItem.KnowledgeMeaningId.Value, out var list))
					{
						contextsBySavedItem[card.SavedItemId.Value] = list;
					}
				}
			}
		}

		return contextsBySavedItem;
	}
}
