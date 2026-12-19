using Rakushu.Application.Usecases.Learning.Tracking.GetKrashenVideoRecommendations;
using Rakushu.Domain.Entities.Identity.User;

namespace Rakushu.Application.Abstractions.Persistence.Queries;

public sealed record CandidateCuratedVideoProjection(
	Guid VideoId,
	string Title,
	TimeSpan Duration,
	Guid ContentCategoryId,
	string? CategoryName,
	Guid? SeriesId,
	string? SeriesTitle,
	int SortOrder,
	DateTimeOffset CreatedAt,
	string? ThumbnailStorageKey,
	IReadOnlyList<(Guid UnitId, Guid MeaningId)> VocabPairs);

public interface IVideoRecommendationQueryService
{
	Task<IReadOnlyList<EncounterMeaningAggregate>> GetUserEncounterAggregatesAsync(
		UserId userId,
		CancellationToken cancellationToken = default);

	Task<IReadOnlyList<SavedItemLatestReviewProjection>> GetUserSavedItemLatestReviewsAsync(
		UserId userId,
		CancellationToken cancellationToken = default);

	Task<IReadOnlyList<RecoveryEncounterAggregate>> GetPostFailureEncounterAggregatesAsync(
		UserId userId,
		IReadOnlyDictionary<Guid, DateTimeOffset> failedMeaningCutoffs,
		CancellationToken cancellationToken = default);

	Task<IReadOnlySet<Guid>> GetCompletedVideoIdsAsync(
		UserId userId,
		CancellationToken cancellationToken = default);

	Task<IReadOnlyDictionary<Guid, int>> GetUserInterestPrioritiesAsync(
		UserId userId,
		CancellationToken cancellationToken = default);

	Task<IReadOnlyList<CandidateCuratedVideoProjection>> GetCandidateCuratedVideosAsync(
		IReadOnlySet<Guid> excludedVideoIds,
		bool includeVocabulary = true,
		CancellationToken cancellationToken = default,
		Guid? excludeSeriesId = null);
}
