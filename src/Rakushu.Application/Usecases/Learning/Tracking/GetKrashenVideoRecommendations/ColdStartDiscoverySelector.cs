using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Rakushu.Application.Abstractions.Persistence.Queries;

namespace Rakushu.Application.Usecases.Learning.Tracking.GetKrashenVideoRecommendations;

internal static class ColdStartDiscoverySelector
{
	public static string BuildDailySeed(Guid userId, DateTimeOffset utcNow)
	{
		var localTime = utcNow.ToOffset(TimeSpan.FromHours(VideoRecommendationConstants.VietnamUtcOffsetHours));
		return string.Create(
			CultureInfo.InvariantCulture,
			$"{userId:D}:{localTime:yyyy-MM-dd}");
	}

	public static ulong ComputeStableHash(string seed, string key)
	{
		byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{seed}|{key}"));
		return BinaryPrimitives.ReadUInt64BigEndian(hash);
	}

	public static IReadOnlyList<CandidateCuratedVideoProjection> Select(
		IReadOnlyList<CandidateCuratedVideoProjection> candidates,
		IReadOnlySet<Guid> completedVideoIds,
		Guid userId,
		DateTimeOffset utcNow,
		int limit)
	{
		if (limit <= 0 || candidates.Count == 0)
		{
			return [];
		}

		string seed = BuildDailySeed(userId, utcNow);
		var uniqueCandidates = candidates
			.DistinctBy(c => c.VideoId)
			.ToList();

		var uncompletedPool = uniqueCandidates
			.Where(c => !completedVideoIds.Contains(c.VideoId))
			.ToList();
		var completedPool = uniqueCandidates
			.Where(c => completedVideoIds.Contains(c.VideoId))
			.ToList();

		var result = new List<CandidateCuratedVideoProjection>(Math.Min(limit, uniqueCandidates.Count));
		var selectedVideoIds = new HashSet<Guid>();
		var selectedSeriesKeys = new HashSet<Guid>();
		var categoryCounts = new Dictionary<Guid, int>();
		Guid? lastCategoryId = null;

		// Steps 1 & 2: Uncompleted videos, diverse categories (Round Robin) and unique series first
		SelectFromPool(
			uncompletedPool,
			enforceUniqueSeries: true,
			seed,
			limit,
			result,
			selectedVideoIds,
			selectedSeriesKeys,
			categoryCounts,
			ref lastCategoryId);

		// Step 3: Uncompleted videos, allow additional episodes from already-represented series
		if (result.Count < limit)
		{
			SelectFromPool(
				uncompletedPool,
				enforceUniqueSeries: false,
				seed,
				limit,
				result,
				selectedVideoIds,
				selectedSeriesKeys,
				categoryCounts,
				ref lastCategoryId);
		}

		// Step 4a: Completed videos, diverse categories and unique series first
		if (result.Count < limit)
		{
			SelectFromPool(
				completedPool,
				enforceUniqueSeries: true,
				seed,
				limit,
				result,
				selectedVideoIds,
				selectedSeriesKeys,
				categoryCounts,
				ref lastCategoryId);
		}

		// Step 4b: Completed videos, allow additional episodes from already-represented series
		if (result.Count < limit)
		{
			SelectFromPool(
				completedPool,
				enforceUniqueSeries: false,
				seed,
				limit,
				result,
				selectedVideoIds,
				selectedSeriesKeys,
				categoryCounts,
				ref lastCategoryId);
		}

		return result;
	}

	private static void SelectFromPool(
		IReadOnlyList<CandidateCuratedVideoProjection> pool,
		bool enforceUniqueSeries,
		string seed,
		int limit,
		List<CandidateCuratedVideoProjection> result,
		HashSet<Guid> selectedVideoIds,
		HashSet<Guid> selectedSeriesKeys,
		Dictionary<Guid, int> categoryCounts,
		ref Guid? lastCategoryId)
	{
		if (pool.Count == 0 || result.Count >= limit)
		{
			return;
		}

		// Pre-group remaining episodes by Category -> SeriesGroupKey, ordered by SortOrder ASC
		var byCategory = pool
			.Where(v => !selectedVideoIds.Contains(v.VideoId))
			.GroupBy(v => v.ContentCategoryId)
			.ToDictionary(
				catGroup => catGroup.Key,
				catGroup => catGroup
					.GroupBy(GetSeriesGroupKey)
					.Select(sg => new SeriesQueue(
						SeriesKey: sg.Key,
						CategoryId: catGroup.Key,
						SeriesRank: ComputeStableHash(seed, $"series:{sg.Key:D}"),
						Episodes: new Queue<CandidateCuratedVideoProjection>(
							sg.OrderBy(v => v.SortOrder)
								.ThenByDescending(v => v.CreatedAt)
								.ThenBy(v => ComputeStableHash(seed, $"video:{v.VideoId:D}"))
								.ThenBy(v => v.VideoId))))
					.OrderBy(sq => sq.SeriesRank)
					.ThenBy(sq => sq.SeriesKey)
					.ToList());

		while (result.Count < limit)
		{
			var eligibleCategories = byCategory
				.Where(kvp => HasEligibleSeries(kvp.Value, enforceUniqueSeries, selectedSeriesKeys))
				.Select(kvp => kvp.Key)
				.ToList();

			if (eligibleCategories.Count == 0)
			{
				break;
			}

			var prevCategoryId = lastCategoryId;
			var nonAdjacentCategories = prevCategoryId.HasValue
				? eligibleCategories.Where(catId => catId != prevCategoryId.Value).ToList()
				: eligibleCategories;

			var candidateCategories = nonAdjacentCategories.Count > 0
				? nonAdjacentCategories
				: eligibleCategories;

			Guid chosenCategoryId = candidateCategories
				.OrderBy(catId => categoryCounts.GetValueOrDefault(catId, 0))
				.ThenBy(catId => ComputeStableHash(seed, $"cat:{catId:D}"))
				.ThenBy(catId => catId)
				.First();

			var seriesList = byCategory[chosenCategoryId];
			var chosenSeries = seriesList
				.Where(sq => sq.Episodes.Count > 0 && (!enforceUniqueSeries || !selectedSeriesKeys.Contains(sq.SeriesKey)))
				.OrderBy(sq => selectedSeriesKeys.Contains(sq.SeriesKey) ? 1 : 0)
				.ThenBy(sq => sq.Episodes.Peek().SortOrder)
				.ThenBy(sq => sq.SeriesRank)
				.ThenBy(sq => sq.SeriesKey)
				.First();

			var chosenVideo = chosenSeries.Episodes.Dequeue();
			result.Add(chosenVideo);
			selectedVideoIds.Add(chosenVideo.VideoId);
			selectedSeriesKeys.Add(chosenSeries.SeriesKey);
			categoryCounts[chosenCategoryId] = categoryCounts.GetValueOrDefault(chosenCategoryId, 0) + 1;
			lastCategoryId = chosenCategoryId;
		}
	}

	private static bool HasEligibleSeries(
		List<SeriesQueue> seriesQueues,
		bool enforceUniqueSeries,
		HashSet<Guid> selectedSeriesKeys)
	{
		foreach (var sq in seriesQueues)
		{
			if (sq.Episodes.Count > 0 && (!enforceUniqueSeries || !selectedSeriesKeys.Contains(sq.SeriesKey)))
			{
				return true;
			}
		}

		return false;
	}

	private static Guid GetSeriesGroupKey(CandidateCuratedVideoProjection video)
		=> video.SeriesId ?? video.VideoId;

	private sealed record SeriesQueue(
		Guid SeriesKey,
		Guid CategoryId,
		ulong SeriesRank,
		Queue<CandidateCuratedVideoProjection> Episodes);
}
