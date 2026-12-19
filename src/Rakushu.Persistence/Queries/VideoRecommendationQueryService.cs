using Microsoft.EntityFrameworkCore;
using Rakushu.Application.Abstractions.Persistence.Queries;
using Rakushu.Application.Usecases.Learning.Tracking.GetKrashenVideoRecommendations;
using Rakushu.Domain.Entities.Identity.User;
using Rakushu.Domain.Entities.Knowledge.KnowledgeMeaning;
using Rakushu.Domain.Entities.Material.Series;
using Rakushu.Domain.Entities.Material.Video;
using Rakushu.Domain.Entities.Material.Video.MediaAsset;

namespace Rakushu.Persistence.Queries;

internal sealed class VideoRecommendationQueryService : IVideoRecommendationQueryService
{
	private readonly RakushuDbContext _context;

	public VideoRecommendationQueryService(RakushuDbContext context)
	{
		_context = context;
	}

	public async Task<IReadOnlyList<EncounterMeaningAggregate>> GetUserEncounterAggregatesAsync(
		UserId userId,
		CancellationToken cancellationToken = default)
	{
		var rows = await _context.LearnerEncounteredLearningUnits
			.AsNoTracking()
			.Where(e => e.UserId == userId)
			.GroupBy(e => new { e.KnowledgeMeaningId, e.KnowledgeUnitId })
			.Select(g => new
			{
				MeaningId = g.Key.KnowledgeMeaningId.Value,
				UnitId = g.Key.KnowledgeUnitId.Value,
				TotalEffectiveEncounters = g.Sum(x => x.EncounterCount),
				DistinctVideoCount = g.Select(x => x.VideoId).Distinct().Count()
			})
			.ToListAsync(cancellationToken);

		return rows
			.Select(r => new EncounterMeaningAggregate(
				r.MeaningId,
				r.UnitId,
				r.TotalEffectiveEncounters,
				r.DistinctVideoCount))
			.ToList();
	}

	public async Task<IReadOnlyList<SavedItemLatestReviewProjection>> GetUserSavedItemLatestReviewsAsync(
		UserId userId,
		CancellationToken cancellationToken = default)
	{
		var rows = await _context.SavedItems
			.AsNoTracking()
			.Where(s => s.UserId == userId && s.IsActive)
			.Select(s => new
			{
				MeaningId = s.KnowledgeMeaningId.Value,
				UnitId = s.KnowledgeMeaning.KnowledgeUnitId.Value,
				s.IsActive,
				LatestReview = s.Schedule != null
					? s.Schedule.Details
						.OrderByDescending(d => d.ReviewNumber)
						.Select(d => new
						{
							Quality = (int?)d.Quality,
							Repetitions = (int?)d.Repetitions,
							IntervalDays = (int?)d.IntervalDays,
							ReviewedAt = (DateTimeOffset?)d.ReviewedAt
						})
						.FirstOrDefault()
					: null
			})
			.ToListAsync(cancellationToken);

		return rows
			.Select(r => new SavedItemLatestReviewProjection(
				r.MeaningId,
				r.UnitId,
				r.IsActive,
				r.LatestReview?.Quality,
				r.LatestReview?.Repetitions,
				r.LatestReview?.IntervalDays,
				r.LatestReview?.ReviewedAt))
			.ToList();
	}

	public async Task<IReadOnlyList<RecoveryEncounterAggregate>> GetPostFailureEncounterAggregatesAsync(
		UserId userId,
		IReadOnlyDictionary<Guid, DateTimeOffset> failedMeaningCutoffs,
		CancellationToken cancellationToken = default)
	{
		if (failedMeaningCutoffs.Count == 0)
		{
			return [];
		}

		var failedMeaningIds = failedMeaningCutoffs.Keys
			.Select(KnowledgeMeaningId.From)
			.ToList();
		var minCutoff = failedMeaningCutoffs.Values.Min();

		var events = await _context.LearnerEncounterEvents
			.AsNoTracking()
			.Where(ev => ev.UserId == userId
				&& failedMeaningIds.Contains(ev.KnowledgeMeaningId)
				&& ev.EncounteredAt > minCutoff)
			.Select(ev => new
			{
				MeaningId = ev.KnowledgeMeaningId.Value,
				VideoId = ev.VideoId.Value,
				ev.EncounteredAt
			})
			.ToListAsync(cancellationToken);

		return events
			.Where(ev => failedMeaningCutoffs.TryGetValue(ev.MeaningId, out var cutoff) && ev.EncounteredAt > cutoff)
			.GroupBy(ev => ev.MeaningId)
			.Select(g => new RecoveryEncounterAggregate(
				g.Key,
				g.Count(),
				g.Select(x => x.VideoId).Distinct().Count()))
			.ToList();
	}

	public async Task<IReadOnlySet<Guid>> GetCompletedVideoIdsAsync(
		UserId userId,
		CancellationToken cancellationToken = default)
	{
		var ids = await _context.LearnerVideoProgresses
			.AsNoTracking()
			.Where(p => p.UserId == userId && p.IsCompleted)
			.Select(p => p.VideoId.Value)
			.ToListAsync(cancellationToken);

		return ids.ToHashSet();
	}

	public async Task<IReadOnlyDictionary<Guid, int>> GetUserInterestPrioritiesAsync(
		UserId userId,
		CancellationToken cancellationToken = default)
	{
		var rows = await _context.Profiles
			.AsNoTracking()
			.Where(p => p.UserId == userId)
			.SelectMany(p => p.Interests)
			.Select(i => new
			{
				CategoryId = i.ContentCategoryId.Value,
				i.Priority
			})
			.ToListAsync(cancellationToken);

		var map = new Dictionary<Guid, int>();
		foreach (var row in rows)
		{
			if (!map.TryGetValue(row.CategoryId, out var existing) || row.Priority < existing)
			{
				map[row.CategoryId] = row.Priority;
			}
		}

		return map;
	}

	public async Task<IReadOnlyList<CandidateCuratedVideoProjection>> GetCandidateCuratedVideosAsync(
		IReadOnlySet<Guid> excludedVideoIds,
		bool includeVocabulary = true,
		CancellationToken cancellationToken = default,
		Guid? excludeSeriesId = null)
	{
		SeriesId? excludedSeriesEntityId = excludeSeriesId.HasValue && excludeSeriesId.Value != Guid.Empty
			? SeriesId.From(excludeSeriesId.Value)
			: null;

		var videos = await _context.Videos
			.AsNoTracking()
			.Where(v => v.SourceType == VideoSource.Curated
				&& v.Status == VideoStatus.Ready
				&& (v.SeriesId == null || (v.Series != null && v.Series.IsActive))
				&& (excludedSeriesEntityId == null || v.SeriesId == null || v.SeriesId != excludedSeriesEntityId))
			.Select(v => new
			{
				VideoId = v.Id.Value,
				v.Title,
				v.Duration,
				ContentCategoryId = v.ContentCategoryId.Value,
				CategoryName = v.ContentCategory != null ? v.ContentCategory.Name : null,
				SeriesId = v.SeriesId != null ? v.SeriesId.Value : (Guid?)null,
				SeriesTitle = v.Series != null ? v.Series.Name : null,
				v.SortOrder,
				v.CreatedAt,
				ThumbnailStorageKey = v.MediaAssets
					.Where(a => a.AssetType == MediaAssetType.Thumbnail && !string.IsNullOrEmpty(a.StorageKey))
					.Select(a => a.StorageKey)
					.FirstOrDefault()
			})
			.ToListAsync(cancellationToken);

		var filteredVideos = videos
			.Where(v => !excludedVideoIds.Contains(v.VideoId)
				&& (!excludeSeriesId.HasValue || v.SeriesId != excludeSeriesId.Value))
			.ToList();

		if (filteredVideos.Count == 0)
		{
			return [];
		}

		Dictionary<Guid, IReadOnlyList<(Guid UnitId, Guid MeaningId)>> vocabByVideo = [];
		if (includeVocabulary)
		{
			var vocabRows = await _context.LearningUnits
				.AsNoTracking()
				.Where(lu => lu.TranscriptSegment.Transcript.Video.SourceType == VideoSource.Curated
					&& lu.TranscriptSegment.Transcript.Video.Status == VideoStatus.Ready
					&& (lu.TranscriptSegment.Transcript.Video.SeriesId == null
						|| (lu.TranscriptSegment.Transcript.Video.Series != null
							&& lu.TranscriptSegment.Transcript.Video.Series.IsActive))
					&& (excludedSeriesEntityId == null
						|| lu.TranscriptSegment.Transcript.Video.SeriesId == null
						|| lu.TranscriptSegment.Transcript.Video.SeriesId != excludedSeriesEntityId))
				.Select(lu => new
				{
					VideoId = lu.TranscriptSegment.Transcript.VideoId.Value,
					UnitId = lu.KnowledgeMeaning.KnowledgeUnitId.Value,
					MeaningId = lu.KnowledgeMeaningId.Value
				})
				.ToListAsync(cancellationToken);

			vocabByVideo = vocabRows
				.GroupBy(r => r.VideoId)
				.ToDictionary(
					g => g.Key,
					g => (IReadOnlyList<(Guid UnitId, Guid MeaningId)>)g
						.Select(x => (x.UnitId, x.MeaningId))
						.Distinct()
						.ToList());
		}

		return filteredVideos
			.Select(v => new CandidateCuratedVideoProjection(
				v.VideoId,
				v.Title,
				v.Duration,
				v.ContentCategoryId,
				v.CategoryName,
				v.SeriesId,
				v.SeriesTitle,
				v.SortOrder,
				v.CreatedAt,
				v.ThumbnailStorageKey,
				vocabByVideo.GetValueOrDefault(v.VideoId, [])))
			.ToList();
	}
}
