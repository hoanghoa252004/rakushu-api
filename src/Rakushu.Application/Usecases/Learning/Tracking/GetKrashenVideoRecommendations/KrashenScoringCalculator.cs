namespace Rakushu.Application.Usecases.Learning.Tracking.GetKrashenVideoRecommendations;

public static class KrashenScoringCalculator
{
	public static int CalculateComprehensibilityScore(double knownRatio)
	{
		double clamped = Math.Clamp(knownRatio, 0.0, 1.0);
		double rawScore = clamped <= VideoRecommendationConstants.IdealKnownRatio
			? (clamped / VideoRecommendationConstants.IdealKnownRatio)
				* VideoRecommendationConstants.MaxComprehensibilityScore
			: VideoRecommendationConstants.MaxComprehensibilityScore
				- ((clamped - VideoRecommendationConstants.IdealKnownRatio)
					/ (1.0 - VideoRecommendationConstants.IdealKnownRatio))
				* (VideoRecommendationConstants.MaxComprehensibilityScore
					- VideoRecommendationConstants.FullReviewComprehensibilityScore);

		return (int)Math.Clamp(
			Math.Round(rawScore, MidpointRounding.AwayFromZero),
			0,
			VideoRecommendationConstants.MaxComprehensibilityScore);
	}

	public static string ClassifyDifficulty(double knownRatio)
	{
		if (knownRatio < VideoRecommendationConstants.MinIdealRatio)
		{
			return "Challenging";
		}

		if (knownRatio <= VideoRecommendationConstants.MaxIdealRatio)
		{
			return "Ideal";
		}

		return "Review";
	}

	public static int CalculateRankingScore(int comprehensibilityScore, bool matchesInterest)
	{
		return comprehensibilityScore + (matchesInterest ? VideoRecommendationConstants.InterestBonus : 0);
	}

	public static string BuildRecommendationReason(
		string? difficultyLabel,
		int? knownCount,
		int? totalCount,
		int? newCount,
		bool matchesInterest,
		bool canCalculateScore,
		string? categoryName)
	{
		if (!canCalculateScore || !knownCount.HasValue || !totalCount.HasValue || totalCount.Value <= 0)
		{
			return matchesInterest && !string.IsNullOrWhiteSpace(categoryName)
				? $"Thuộc thể loại yêu thích {categoryName} của bạn."
				: "Video tuyển chọn phù hợp để bắt đầu luyện nghe.";
		}

		int pct = (int)Math.Round((knownCount.Value * 100.0) / totalCount.Value, MidpointRounding.AwayFromZero);
		int safeNew = Math.Max(0, newCount ?? (totalCount.Value - knownCount.Value));

		return difficultyLabel switch
		{
			"Ideal" => $"Độ quen thuộc ước tính {pct}% ({knownCount.Value}/{totalCount.Value} từ), {safeNew} từ có thể chưa quen — Phù hợp để nâng cao năng lực.",
			"Review" => $"Độ quen thuộc ước tính {pct}% ({knownCount.Value}/{totalCount.Value} từ) — Phù hợp để ôn tập.",
			_ => $"Độ quen thuộc ước tính {pct}% ({knownCount.Value}/{totalCount.Value} từ), {safeNew} từ có thể chưa quen — Thử thách mở rộng vốn từ.",
		};
	}
}
