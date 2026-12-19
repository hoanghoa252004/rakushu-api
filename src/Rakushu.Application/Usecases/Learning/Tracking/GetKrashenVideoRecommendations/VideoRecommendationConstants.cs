namespace Rakushu.Application.Usecases.Learning.Tracking.GetKrashenVideoRecommendations;

public static class VideoRecommendationConstants
{
	public const int MinEffectiveEncounterCountForKnown = 5;
	public const int MinDistinctVideosForKnown = 2;
	public const int EffectiveEncounterCooldownMinutes = 30;
	public const int MinSrsQualityForKnown = 3;
	public const int MinSrsRepetitionsForKnown = 2;
	public const int MinSrsIntervalDaysForKnown = 6;
	public const int MinRecoveryEncounters = 3;
	public const int MinRecoveryDistinctVideos = 2;
	public const int MinKnownVocabularyForRecommendation = 20;
	public const double IdealKnownRatio = 0.825;
	public const double MinIdealRatio = 0.70;
	public const double MaxIdealRatio = 0.92;
	public const int MaxComprehensibilityScore = 100;
	public const int FullReviewComprehensibilityScore = 75;
	public const int InterestBonus = 5;
	public const int MaxRankingScore = 105;
	public const double VideoCompletionThreshold = 0.90;
	public const int InterestRecommendationLimit = 12;
	public const int AbilityRecommendationLimit = 4;

	public const string ModeInterest = "interest";
	public const string ModeAbility = "ability";

	public const string StrategyDiscovery = "discovery";
	public const string StrategyInterest = "interest";
	public const string StrategyAbility = "ability";
	public const string StrategyHybrid = "hybrid";

	public const int VietnamUtcOffsetHours = 7;
	public const string DiscoveryRecommendationReason =
		"Video tuyển chọn giúp bạn khám phá nội dung học tập.";
}
