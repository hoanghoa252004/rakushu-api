using MediatR;
using Rakushu.Application.Abstractions.Infrastructure.Authentication;
using Rakushu.Application.Abstractions.Infrastructure.Clock;
using Rakushu.Application.Abstractions.Infrastructure.Storage;
using Rakushu.Application.Abstractions.Persistence.Queries;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Identity.User;

namespace Rakushu.Application.Usecases.Learning.Tracking.GetKrashenVideoRecommendations;

internal sealed class GetKrashenVideoRecommendationsHandler
	: IRequestHandler<GetKrashenVideoRecommendationsQuery, Result<VideoRecommendationsResponseDto>>
{
	private readonly IVideoRecommendationQueryService _queryService;
	private readonly IStorageService _storageService;
	private readonly ICurrentUserContext _currentUserContext;
	private readonly ISystemClock _systemClock;

	public GetKrashenVideoRecommendationsHandler(
		IVideoRecommendationQueryService queryService,
		IStorageService storageService,
		ICurrentUserContext currentUserContext,
		ISystemClock systemClock)
	{
		_queryService = queryService;
		_storageService = storageService;
		_currentUserContext = currentUserContext;
		_systemClock = systemClock;
	}

	public async Task<Result<VideoRecommendationsResponseDto>> Handle(
		GetKrashenVideoRecommendationsQuery request,
		CancellationToken cancellationToken)
	{
		var userId = _currentUserContext.UserId;
		if (userId is null)
		{
			return Result.Failure<VideoRecommendationsResponseDto>(UserErrors.NotFound);
		}

		string normalizedMode = string.Equals(
			request.Mode,
			VideoRecommendationConstants.ModeInterest,
			StringComparison.OrdinalIgnoreCase)
			? VideoRecommendationConstants.ModeInterest
			: VideoRecommendationConstants.ModeAbility;

		var excludedIds = BuildExcludedVideoIds(request.ExcludeVideoId, request.ExcludeVideoIds);

		// 1. Evaluate learner's Known Vocabulary (Immersion 5+2, SRS Known, Failure + Passive Recovery, Polysemy)
		var encounters = await _queryService.GetUserEncounterAggregatesAsync(userId, cancellationToken);
		var savedItemReviews = await _queryService.GetUserSavedItemLatestReviewsAsync(userId, cancellationToken);

		var failedMeaningCutoffs = savedItemReviews
			.Where(s => s.IsActive
				&& s.LatestQuality is < VideoRecommendationConstants.MinSrsQualityForKnown
				&& s.LatestReviewedAt.HasValue)
			.GroupBy(s => s.KnowledgeMeaningId)
			.ToDictionary(
				g => g.Key,
				g => g.OrderByDescending(x => x.LatestReviewedAt!.Value).First().LatestReviewedAt!.Value);

		var recoveryEncounters = failedMeaningCutoffs.Count > 0
			? await _queryService.GetPostFailureEncounterAggregatesAsync(userId, failedMeaningCutoffs, cancellationToken)
			: [];

		var knownResult = LearnerKnownVocabularyEvaluator.Evaluate(
			encounters,
			savedItemReviews,
			recoveryEncounters);

		int globalKnownCount = knownResult.KnownUnitIds.Count;
		bool hasEnoughLearningData = globalKnownCount >= VideoRecommendationConstants.MinKnownVocabularyForRecommendation;
		var interestPriorities = await _queryService.GetUserInterestPrioritiesAsync(userId, cancellationToken);
		bool hasInterests = interestPriorities.Count > 0;

		string recommendationStrategy = ResolveStrategy(normalizedMode, hasInterests, hasEnoughLearningData);

		// Cold Start short-circuit for mode=ability
		if (normalizedMode == VideoRecommendationConstants.ModeAbility && !hasEnoughLearningData)
		{
			return Result.Success(new VideoRecommendationsResponseDto(
				Mode: normalizedMode,
				HasEnoughLearningData: false,
				KnownVocabularyCount: globalKnownCount,
				MinimumKnownVocabularyCount: VideoRecommendationConstants.MinKnownVocabularyForRecommendation,
				CanCalculateScore: false,
				Items: [],
				HasInterests: hasInterests,
				RecommendationStrategy: recommendationStrategy));
		}

		// 2. Load completed videos and candidate curated videos (skip LearningUnits query during Cold Start)
		var completedVideoIds = await _queryService.GetCompletedVideoIdsAsync(userId, cancellationToken);
		var candidates = await _queryService.GetCandidateCuratedVideosAsync(
			excludedIds,
			includeVocabulary: hasEnoughLearningData,
			cancellationToken);

		if (recommendationStrategy == VideoRecommendationConstants.StrategyDiscovery)
		{
			var discoverySelected = ColdStartDiscoverySelector.Select(
				candidates,
				completedVideoIds,
				userId.Value,
				_systemClock.UtcNow,
				request.Limit);

			var discoveryItems = new List<KrashenVideoRecommendationDto>(discoverySelected.Count);
			foreach (var video in discoverySelected)
			{
				string? thumbnailUrl = await ResolveThumbnailUrlAsync(video.ThumbnailStorageKey, cancellationToken);
				double durationSecs = Math.Round(video.Duration.TotalSeconds, 2);

				discoveryItems.Add(new KrashenVideoRecommendationDto(
					VideoId: video.VideoId,
					Title: video.Title,
					ThumbnailUrl: thumbnailUrl,
					DurationSeconds: durationSecs,
					DurationFormatted: VideoTrackingHelper.FormatDuration(durationSecs),
					CategoryName: video.CategoryName,
					SeriesTitle: video.SeriesTitle,
					TotalVocabularyCount: null,
					KnownVocabularyCount: null,
					NewVocabularyCount: null,
					KnownRatio: null,
					ComprehensibilityScore: null,
					DifficultyLabel: null,
					RecommendationReason: VideoRecommendationConstants.DiscoveryRecommendationReason,
					IsCompleted: completedVideoIds.Contains(video.VideoId),
					MatchesUserInterest: false));
			}

			return Result.Success(new VideoRecommendationsResponseDto(
				Mode: normalizedMode,
				HasEnoughLearningData: false,
				KnownVocabularyCount: globalKnownCount,
				MinimumKnownVocabularyCount: VideoRecommendationConstants.MinKnownVocabularyForRecommendation,
				CanCalculateScore: false,
				Items: discoveryItems,
				HasInterests: false,
				RecommendationStrategy: recommendationStrategy));
		}

		bool useAbilityPipeline = normalizedMode == VideoRecommendationConstants.ModeAbility
			|| recommendationStrategy == VideoRecommendationConstants.StrategyAbility;

		var scoredCandidates = new List<ScoredCandidate>(candidates.Count);

		foreach (var video in candidates)
		{
			bool isCompleted = completedVideoIds.Contains(video.VideoId);
			bool hasInterest = interestPriorities.TryGetValue(video.ContentCategoryId, out int interestPriority);
			if (!hasInterest)
			{
				interestPriority = int.MaxValue;
			}

			var vocabEval = LearnerKnownVocabularyEvaluator.EvaluateVideoVocabulary(
				video.VocabPairs,
				knownResult.KnownMeaningIds);

			if (useAbilityPipeline)
			{
				if (vocabEval.TotalVocabularyCount == 0 || vocabEval.KnownVocabularyCount == 0)
				{
					continue;
				}
			}

			bool canScoreItem = hasEnoughLearningData && vocabEval.TotalVocabularyCount > 0;
			int? totalVocab = canScoreItem ? vocabEval.TotalVocabularyCount : null;
			int? knownVocab = canScoreItem ? vocabEval.KnownVocabularyCount : null;
			int? newVocab = canScoreItem ? vocabEval.NewVocabularyCount : null;
			double? knownRatio = canScoreItem
				? Math.Round((double)vocabEval.KnownVocabularyCount / vocabEval.TotalVocabularyCount, 4)
				: null;
			int? comprehensibilityScore = canScoreItem
				? KrashenScoringCalculator.CalculateComprehensibilityScore(
					(double)vocabEval.KnownVocabularyCount / vocabEval.TotalVocabularyCount)
				: null;
			string? difficultyLabel = canScoreItem
				? KrashenScoringCalculator.ClassifyDifficulty(
					(double)vocabEval.KnownVocabularyCount / vocabEval.TotalVocabularyCount)
				: null;
			int rankingScore = comprehensibilityScore.HasValue
				? KrashenScoringCalculator.CalculateRankingScore(comprehensibilityScore.Value, hasInterest)
				: 0;

			string reason = KrashenScoringCalculator.BuildRecommendationReason(
				difficultyLabel,
				knownVocab,
				totalVocab,
				newVocab,
				hasInterest,
				canScoreItem,
				video.CategoryName);

			scoredCandidates.Add(new ScoredCandidate(
				Video: video,
				IsCompleted: isCompleted,
				MatchesUserInterest: hasInterest,
				InterestPriority: interestPriority,
				TotalVocabularyCount: totalVocab,
				KnownVocabularyCount: knownVocab,
				NewVocabularyCount: newVocab,
				KnownRatio: knownRatio,
				ComprehensibilityScore: comprehensibilityScore,
				DifficultyLabel: difficultyLabel,
				RankingScore: rankingScore,
				RecommendationReason: reason));
		}

		// 3. Rank by strategy, deduplicate by VideoId, and take limit
		IEnumerable<ScoredCandidate> ordered = !useAbilityPipeline
			? scoredCandidates
				.OrderBy(c => c.IsCompleted)
				.ThenByDescending(c => c.MatchesUserInterest)
				.ThenBy(c => c.InterestPriority)
				.ThenByDescending(c => c.ComprehensibilityScore ?? -1)
				.ThenByDescending(c => c.KnownRatio ?? -1)
				.ThenBy(c => c.Video.SortOrder)
				.ThenByDescending(c => c.Video.CreatedAt)
			: scoredCandidates
				.OrderBy(c => c.IsCompleted)
				.ThenByDescending(c => c.DifficultyLabel == "Ideal")
				.ThenByDescending(c => c.RankingScore)
				.ThenByDescending(c => c.ComprehensibilityScore ?? 0)
				.ThenByDescending(c => c.KnownRatio ?? 0)
				.ThenBy(c => c.Video.SortOrder)
				.ThenByDescending(c => c.Video.CreatedAt);

		var selected = ordered
			.DistinctBy(c => c.Video.VideoId)
			.Take(request.Limit)
			.ToList();

		// 4. Generate presigned thumbnail URLs ONLY for the final selected videos
		var items = new List<KrashenVideoRecommendationDto>(selected.Count);
		foreach (var item in selected)
		{
			string? thumbnailUrl = await ResolveThumbnailUrlAsync(item.Video.ThumbnailStorageKey, cancellationToken);
			double durationSecs = Math.Round(item.Video.Duration.TotalSeconds, 2);

			items.Add(new KrashenVideoRecommendationDto(
				VideoId: item.Video.VideoId,
				Title: item.Video.Title,
				ThumbnailUrl: thumbnailUrl,
				DurationSeconds: durationSecs,
				DurationFormatted: VideoTrackingHelper.FormatDuration(durationSecs),
				CategoryName: item.Video.CategoryName,
				SeriesTitle: item.Video.SeriesTitle,
				TotalVocabularyCount: item.TotalVocabularyCount,
				KnownVocabularyCount: item.KnownVocabularyCount,
				NewVocabularyCount: item.NewVocabularyCount,
				KnownRatio: item.KnownRatio,
				ComprehensibilityScore: item.ComprehensibilityScore,
				DifficultyLabel: item.DifficultyLabel,
				RecommendationReason: item.RecommendationReason,
				IsCompleted: item.IsCompleted,
				MatchesUserInterest: item.MatchesUserInterest));
		}

		return Result.Success(new VideoRecommendationsResponseDto(
			Mode: normalizedMode,
			HasEnoughLearningData: hasEnoughLearningData,
			KnownVocabularyCount: globalKnownCount,
			MinimumKnownVocabularyCount: VideoRecommendationConstants.MinKnownVocabularyForRecommendation,
			CanCalculateScore: hasEnoughLearningData,
			Items: items,
			HasInterests: hasInterests,
			RecommendationStrategy: recommendationStrategy));
	}

	private static string ResolveStrategy(
		string normalizedMode,
		bool hasInterests,
		bool hasEnoughLearningData)
	{
		if (normalizedMode == VideoRecommendationConstants.ModeAbility)
		{
			return VideoRecommendationConstants.StrategyAbility;
		}

		return (hasInterests, hasEnoughLearningData) switch
		{
			(false, false) => VideoRecommendationConstants.StrategyDiscovery,
			(true, false) => VideoRecommendationConstants.StrategyInterest,
			(false, true) => VideoRecommendationConstants.StrategyAbility,
			(true, true) => VideoRecommendationConstants.StrategyHybrid
		};
	}

	private static HashSet<Guid> BuildExcludedVideoIds(
		Guid? excludeVideoId,
		IReadOnlyList<Guid>? excludeVideoIds)
	{
		var set = new HashSet<Guid>();
		if (excludeVideoId.HasValue && excludeVideoId.Value != Guid.Empty)
		{
			set.Add(excludeVideoId.Value);
		}

		if (excludeVideoIds is not null)
		{
			foreach (var id in excludeVideoIds)
			{
				if (id != Guid.Empty)
				{
					set.Add(id);
				}
			}
		}

		return set;
	}

	private async Task<string?> ResolveThumbnailUrlAsync(
		string? storageKey,
		CancellationToken cancellationToken)
	{
		if (string.IsNullOrWhiteSpace(storageKey))
		{
			return null;
		}

		if (storageKey.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
			|| storageKey.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
		{
			return storageKey;
		}

		try
		{
			return await _storageService.CreatePresignedReadUrlAsync(storageKey, cancellationToken);
		}
		catch
		{
			return null;
		}
	}

	private sealed record ScoredCandidate(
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
}
