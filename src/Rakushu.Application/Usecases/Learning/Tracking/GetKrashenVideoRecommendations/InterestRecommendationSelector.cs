using Rakushu.Application.Abstractions.Persistence.Queries;

namespace Rakushu.Application.Usecases.Learning.Tracking.GetKrashenVideoRecommendations;

internal sealed record ScoredVideoCandidate(
	CandidateCuratedVideoProjection Video,
	bool IsCompleted,
	bool MatchesUserInterest,
	int InterestPriority,
	int? TotalVocabularyCount,
	int? KnownVocabularyCount,
	int? NewVocabularyCount,
	double? KnownRatio,
	int? ComprehensibilityScore,
	string? DifficultyLabel,
	int RankingScore,
	string RecommendationReason);

internal static class InterestRecommendationSelector
{
	public static IReadOnlyList<ScoredVideoCandidate> Select(
		IReadOnlyList<ScoredVideoCandidate> candidates,
		int limit)
	{
		if (limit <= 0 || candidates.Count == 0)
		{
			return [];
		}

		var unique = candidates
			.DistinctBy(c => c.Video.VideoId)
			.ToList();

		var result = new List<ScoredVideoCandidate>(Math.Min(limit, unique.Count));
		var selectedVideoIds = new HashSet<Guid>();
		var selectedSeriesKeys = new HashSet<Guid>();

		var uncompletedMatched = unique.Where(c => !c.IsCompleted && c.MatchesUserInterest).ToList();
		var uncompletedOthers = unique.Where(c => !c.IsCompleted && !c.MatchesUserInterest).ToList();
		var completedMatched = unique.Where(c => c.IsCompleted && c.MatchesUserInterest).ToList();
		var completedOthers = unique.Where(c => c.IsCompleted && !c.MatchesUserInterest).ToList();

		// 1. Uncompleted + MatchesUserInterest: Round Robin by InterestPriority, 1 per Series first, then relax Series
		SelectMatchedRoundRobin(uncompletedMatched, enforceUniqueSeries: true, limit, result, selectedVideoIds, selectedSeriesKeys);
		SelectMatchedRoundRobin(uncompletedMatched, enforceUniqueSeries: false, limit, result, selectedVideoIds, selectedSeriesKeys);

		// 2. Uncompleted + Other categories: 1 per Series first, then relax Series
		SelectOthersRanked(uncompletedOthers, enforceUniqueSeries: true, limit, result, selectedVideoIds, selectedSeriesKeys);
		SelectOthersRanked(uncompletedOthers, enforceUniqueSeries: false, limit, result, selectedVideoIds, selectedSeriesKeys);

		// 3. Completed + MatchesUserInterest: Round Robin by InterestPriority, 1 per Series first, then relax Series
		SelectMatchedRoundRobin(completedMatched, enforceUniqueSeries: true, limit, result, selectedVideoIds, selectedSeriesKeys);
		SelectMatchedRoundRobin(completedMatched, enforceUniqueSeries: false, limit, result, selectedVideoIds, selectedSeriesKeys);

		// 4. Completed + Other categories: 1 per Series first, then relax Series
		SelectOthersRanked(completedOthers, enforceUniqueSeries: true, limit, result, selectedVideoIds, selectedSeriesKeys);
		SelectOthersRanked(completedOthers, enforceUniqueSeries: false, limit, result, selectedVideoIds, selectedSeriesKeys);

		return result;
	}

	private static void SelectMatchedRoundRobin(
		IReadOnlyList<ScoredVideoCandidate> pool,
		bool enforceUniqueSeries,
		int limit,
		List<ScoredVideoCandidate> result,
		HashSet<Guid> selectedVideoIds,
		HashSet<Guid> selectedSeriesKeys)
	{
		if (pool.Count == 0 || result.Count >= limit)
		{
			return;
		}

		var categoryQueues = pool
			.Where(c => !selectedVideoIds.Contains(c.Video.VideoId))
			.GroupBy(c => c.Video.ContentCategoryId)
			.Select(catGroup => new
			{
				CategoryId = catGroup.Key,
				Priority = catGroup.Min(c => c.InterestPriority),
				SeriesQueues = catGroup
					.GroupBy(c => GetSeriesKey(c.Video))
					.Select(sg => new SeriesQueue(
						SeriesKey: sg.Key,
						Episodes: new Queue<ScoredVideoCandidate>(OrderCandidates(sg))))
					.ToList()
			})
			.OrderBy(c => c.Priority)
			.ThenBy(c => c.CategoryId)
			.ToList();

		bool madeProgress = true;
		while (result.Count < limit && madeProgress)
		{
			madeProgress = false;

			foreach (var category in categoryQueues)
			{
				if (result.Count >= limit)
				{
					break;
				}

				var chosenSeries = category.SeriesQueues
					.Where(sq => sq.Episodes.Count > 0
						&& (!enforceUniqueSeries || !selectedSeriesKeys.Contains(sq.SeriesKey)))
					.OrderBy(sq => selectedSeriesKeys.Contains(sq.SeriesKey) ? 1 : 0)
					.ThenByDescending(sq => sq.Episodes.Peek().ComprehensibilityScore ?? -1)
					.ThenByDescending(sq => sq.Episodes.Peek().KnownRatio ?? -1)
					.ThenBy(sq => sq.Episodes.Peek().Video.SortOrder)
					.ThenByDescending(sq => sq.Episodes.Peek().Video.CreatedAt)
					.ThenBy(sq => sq.SeriesKey)
					.FirstOrDefault();

				if (chosenSeries is null)
				{
					continue;
				}

				var chosen = chosenSeries.Episodes.Dequeue();
				result.Add(chosen);
				selectedVideoIds.Add(chosen.Video.VideoId);
				selectedSeriesKeys.Add(chosenSeries.SeriesKey);
				madeProgress = true;
			}
		}
	}

	private static void SelectOthersRanked(
		IReadOnlyList<ScoredVideoCandidate> pool,
		bool enforceUniqueSeries,
		int limit,
		List<ScoredVideoCandidate> result,
		HashSet<Guid> selectedVideoIds,
		HashSet<Guid> selectedSeriesKeys)
	{
		if (pool.Count == 0 || result.Count >= limit)
		{
			return;
		}

		var ordered = OrderCandidates(pool.Where(c => !selectedVideoIds.Contains(c.Video.VideoId)));
		foreach (var candidate in ordered)
		{
			if (result.Count >= limit)
			{
				break;
			}

			var seriesKey = GetSeriesKey(candidate.Video);
			if (enforceUniqueSeries && selectedSeriesKeys.Contains(seriesKey))
			{
				continue;
			}

			result.Add(candidate);
			selectedVideoIds.Add(candidate.Video.VideoId);
			selectedSeriesKeys.Add(seriesKey);
		}
	}

	private static IEnumerable<ScoredVideoCandidate> OrderCandidates(IEnumerable<ScoredVideoCandidate> candidates)
		=> candidates
			.OrderByDescending(c => c.ComprehensibilityScore ?? -1)
			.ThenByDescending(c => c.KnownRatio ?? -1)
			.ThenBy(c => c.Video.SortOrder)
			.ThenByDescending(c => c.Video.CreatedAt)
			.ThenBy(c => c.Video.VideoId);

	private static Guid GetSeriesKey(CandidateCuratedVideoProjection video)
		=> video.SeriesId ?? video.VideoId;

	private sealed record SeriesQueue(
		Guid SeriesKey,
		Queue<ScoredVideoCandidate> Episodes);
}
