namespace Rakushu.Application.Usecases.Learning.Tracking.GetKrashenVideoRecommendations;

public sealed record EncounterMeaningAggregate(
	Guid KnowledgeMeaningId,
	Guid KnowledgeUnitId,
	int TotalEffectiveEncounters,
	int DistinctVideoCount);

public sealed record SavedItemLatestReviewProjection(
	Guid KnowledgeMeaningId,
	Guid KnowledgeUnitId,
	bool IsActive,
	int? LatestQuality,
	int? LatestRepetitions,
	int? LatestIntervalDays,
	DateTimeOffset? LatestReviewedAt);

public sealed record RecoveryEncounterAggregate(
	Guid KnowledgeMeaningId,
	int EffectiveEncountersAfterFailure,
	int DistinctVideosAfterFailure);

public sealed record LearnerKnownVocabularyResult(
	IReadOnlySet<Guid> KnownMeaningIds,
	IReadOnlySet<Guid> KnownUnitIds);

public sealed record VideoVocabularyEvaluation(
	int TotalVocabularyCount,
	int KnownVocabularyCount,
	int NewVocabularyCount);

public static class LearnerKnownVocabularyEvaluator
{
	public static LearnerKnownVocabularyResult Evaluate(
		IReadOnlyList<EncounterMeaningAggregate> encounters,
		IReadOnlyList<SavedItemLatestReviewProjection> savedItemReviews,
		IReadOnlyList<RecoveryEncounterAggregate> recoveryEncounters)
	{
		var encounterByMeaning = encounters.ToDictionary(e => e.KnowledgeMeaningId);
		var srsByMeaning = savedItemReviews
			.GroupBy(s => s.KnowledgeMeaningId)
			.ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.LatestReviewedAt).First());
		var recoveryByMeaning = recoveryEncounters.ToDictionary(r => r.KnowledgeMeaningId);

		var allMeaningIds = new HashSet<Guid>();
		foreach (var e in encounters) allMeaningIds.Add(e.KnowledgeMeaningId);
		foreach (var s in savedItemReviews) allMeaningIds.Add(s.KnowledgeMeaningId);

		var knownMeaningIds = new HashSet<Guid>();
		var knownUnitIds = new HashSet<Guid>();

		foreach (var meaningId in allMeaningIds)
		{
			encounterByMeaning.TryGetValue(meaningId, out var enc);
			srsByMeaning.TryGetValue(meaningId, out var srs);

			bool knownByImmersion = enc is not null
				&& enc.TotalEffectiveEncounters >= VideoRecommendationConstants.MinEffectiveEncounterCountForKnown
				&& enc.DistinctVideoCount >= VideoRecommendationConstants.MinDistinctVideosForKnown;

			bool knownBySrs = srs is not null
				&& srs.IsActive
				&& srs.LatestQuality >= VideoRecommendationConstants.MinSrsQualityForKnown
				&& (srs.LatestRepetitions >= VideoRecommendationConstants.MinSrsRepetitionsForKnown
					|| srs.LatestIntervalDays >= VideoRecommendationConstants.MinSrsIntervalDaysForKnown);

			bool hasFailedLatestReview = srs is not null
				&& srs.IsActive
				&& srs.LatestQuality is < VideoRecommendationConstants.MinSrsQualityForKnown
				&& srs.LatestReviewedAt.HasValue;

			bool isKnown;
			if (hasFailedLatestReview)
			{
				recoveryByMeaning.TryGetValue(meaningId, out var rec);
				bool recoveredByImmersion = rec is not null
					&& rec.EffectiveEncountersAfterFailure >= VideoRecommendationConstants.MinRecoveryEncounters
					&& rec.DistinctVideosAfterFailure >= VideoRecommendationConstants.MinRecoveryDistinctVideos;

				isKnown = knownByImmersion && recoveredByImmersion;
			}
			else
			{
				isKnown = knownByImmersion || knownBySrs;
			}

			if (isKnown)
			{
				knownMeaningIds.Add(meaningId);
				var unitId = enc?.KnowledgeUnitId ?? srs?.KnowledgeUnitId ?? Guid.Empty;
				if (unitId != Guid.Empty)
				{
					knownUnitIds.Add(unitId);
				}
			}
		}

		return new LearnerKnownVocabularyResult(knownMeaningIds, knownUnitIds);
	}

	/// <summary>
	/// Counts each distinct KnowledgeUnitId once per video. For polysemous units appearing with multiple
	/// meanings in the same video, the unit is treated as known only if every meaning used in that video is known.
	/// </summary>
	public static VideoVocabularyEvaluation EvaluateVideoVocabulary(
		IReadOnlyList<(Guid UnitId, Guid MeaningId)> vocabPairs,
		IReadOnlySet<Guid> knownMeaningIds)
	{
		if (vocabPairs.Count == 0)
		{
			return new VideoVocabularyEvaluation(0, 0, 0);
		}

		int totalUnits = 0;
		int knownUnits = 0;

		foreach (var group in vocabPairs.GroupBy(p => p.UnitId))
		{
			totalUnits++;
			bool allMeaningsInVideoKnown = group
				.Select(p => p.MeaningId)
				.Distinct()
				.All(knownMeaningIds.Contains);

			if (allMeaningsInVideoKnown)
			{
				knownUnits++;
			}
		}

		return new VideoVocabularyEvaluation(
			totalUnits,
			knownUnits,
			Math.Max(0, totalUnits - knownUnits));
	}
}
