using MediatR;
using Rakushu.Application.Abstractions.Infrastructure.Authentication;
using Rakushu.Application.Abstractions.Infrastructure.Storage;
using Rakushu.Application.Usecases.Learning.Srs;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Identity.User;
using Rakushu.Domain.Entities.Learning.LearnerVideoProgress;
using Rakushu.Domain.Entities.Material.LearningUnit;
using Rakushu.Domain.Entities.Srs.SavedItem;

namespace Rakushu.Application.Usecases.Learning.Srs.SavedItem.GetSavedItemById;

internal sealed class GetSavedItemByIdHandler : IRequestHandler<GetSavedItemByIdQuery, Result<SavedItemDetailDto>>
{
	private readonly ISavedItemRepository _savedItemRepository;
	private readonly ILearningUnitRepository _learningUnitRepository;
	private readonly ILearnerVideoProgressRepository _learnerVideoProgressRepository;
	private readonly ILearnerListeningFilter _learnerListeningFilter;
	private readonly IStorageService _storageService;
	private readonly ICurrentUserContext _currentUserContext;

	public GetSavedItemByIdHandler(
		ISavedItemRepository savedItemRepository,
		ILearningUnitRepository learningUnitRepository,
		ILearnerVideoProgressRepository learnerVideoProgressRepository,
		ILearnerListeningFilter learnerListeningFilter,
		IStorageService storageService,
		ICurrentUserContext currentUserContext)
	{
		_savedItemRepository = savedItemRepository;
		_learningUnitRepository = learningUnitRepository;
		_learnerVideoProgressRepository = learnerVideoProgressRepository;
		_learnerListeningFilter = learnerListeningFilter;
		_storageService = storageService;
		_currentUserContext = currentUserContext;
	}

	public async Task<Result<SavedItemDetailDto>> Handle(
		GetSavedItemByIdQuery request,
		CancellationToken cancellationToken)
	{
		var userId = _currentUserContext.UserId;
		if (userId is null)
			return Result.Failure<SavedItemDetailDto>(UserErrors.NotFound);

		var itemId = SavedItemId.From(request.Id);
		var item = await _savedItemRepository.GetByIdAsync(itemId, cancellationToken);
		if (item is null || item.UserId != userId)
			return Result.Failure<SavedItemDetailDto>(SavedItemErrors.NotFound);

		var watchedByVideo = await _learnerVideoProgressRepository.GetWatchedVideoProgressMapByUserAsync(userId, cancellationToken);
		var videoContextDtos = new List<SrsItemVideoContextDto>();

		if (watchedByVideo.Count > 0)
		{
			var rawContexts = await _learningUnitRepository.GetMediaContextsByMeaningIdsAndVideoIdsAsync(
				[item.KnowledgeMeaningId.Value],
				watchedByVideo.Keys.ToList(),
				cancellationToken);

			var filteredContexts = new List<LearningUnitMediaContext>();
			if (rawContexts.TryGetValue(item.KnowledgeMeaningId.Value, out var contextsForMeaning))
			{
				var seenSegments = new HashSet<Guid>();
				foreach (var mc in contextsForMeaning)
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

					filteredContexts.Add(mc);
				}
			}

			var presignedUrlCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

			foreach (var media in filteredContexts)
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

				videoContextDtos.Add(new SrsItemVideoContextDto(
					media.VideoId,
					media.VideoTitle,
					videoUrl,
					media.StartTime,
					media.EndTime,
					media.OriginalSentence,
					media.TranslatedSentence,
					media.StartTokenIndex,
					media.EndTokenIndex,
					media.TranscriptSegmentId,
					media.LearningUnitId));
			}
		}

		return Result.Success(new SavedItemDetailDto(
			item.Id.Value,
			item.KnowledgeMeaningId.Value,
			item.Expression,
			item.Reading,
			item.Meaning,
			item.IsActive,
			item.SavedAt,
			videoContextDtos,
			item.IsRevoked,
			item.IsKnowledgeUnitActive));
	}
}
