using Microsoft.EntityFrameworkCore;
using Rakushu.Application.Common.Time;
using Rakushu.Application.Usecases.Analytics.Curator;
using Rakushu.Domain.Entities.Srs.BankQuestion;
using Rakushu.Domain.Entities.Srs.QuizAttempt;
using Rakushu.Domain.Entities.Srs.QuizAttempt.QuizAttemptItem;

namespace Rakushu.Persistence.Queries;

internal sealed partial class CuratorAnalyticsQueryService
{
	private const string UnknownJlptLevel = "UNKNOWN";
	private static readonly string[] CanonicalJlptLevels = ["N5", "N4", "N3", "N2", "N1"];

	private sealed class HighErrorQuestionAggregateRow
	{
		public BankQuestionId BankQuestionId { get; init; } = null!;
		public string LevelCode { get; init; } = UnknownJlptLevel;
		public int TotalAnswers { get; init; }
		public int WrongAnswers { get; init; }
	}

	private IQueryable<QuizAttemptItem> BuildFinalizedAnsweredItemsQuery(DateTimeOffset windowStartUtc)
	{
		return _context.QuizAttemptItems
			.AsNoTracking()
			.Where(qai =>
				(qai.QuizAttempt.Status == QuizAttemptStatus.Completed
					|| qai.QuizAttempt.Status == QuizAttemptStatus.Expired)
				&& (qai.QuizAttempt.CompletedAt ?? qai.QuizAttempt.UpdatedAt) >= windowStartUtc
				&& qai.IsCorrect != null);
	}

	private IQueryable<HighErrorQuestionAggregateRow> BuildHighErrorQuestionAggregatesQuery(
		DateTimeOffset windowStartUtc,
		int minAnswers,
		string? questionTypeCode = null,
		string? search = null)
	{
		var query = BuildFinalizedAnsweredItemsQuery(windowStartUtc);

		if (!string.IsNullOrWhiteSpace(questionTypeCode)
			&& !string.Equals(questionTypeCode, "ALL", StringComparison.OrdinalIgnoreCase))
		{
			string normalizedType = questionTypeCode.Trim().ToUpperInvariant();
			query = query.Where(qai => qai.Question.BankQuestion.QuestionType.Code.ToUpper() == normalizedType);
		}

		if (!string.IsNullOrWhiteSpace(search))
		{
			string pattern = $"%{EscapeLikePattern(search.Trim())}%";
			query = query.Where(qai =>
				EF.Functions.ILike(qai.Question.BankQuestion.Question, pattern, "\\")
				|| EF.Functions.ILike(qai.Question.BankQuestion.KnowledgeMeaning.KnowledgeUnit.Expression, pattern, "\\")
				|| EF.Functions.ILike(qai.Question.BankQuestion.KnowledgeMeaning.KnowledgeUnit.Reading, pattern, "\\"));
		}

		return query
			.GroupBy(qai => new
			{
				qai.Question.BankQuestionId,
				LevelCode = qai.Question.BankQuestion.KnowledgeMeaning.KnowledgeUnit.ProficiencyLevel != null
					&& CanonicalJlptLevels.Contains(qai.Question.BankQuestion.KnowledgeMeaning.KnowledgeUnit.ProficiencyLevel.Code.Trim().ToUpper())
						? qai.Question.BankQuestion.KnowledgeMeaning.KnowledgeUnit.ProficiencyLevel.Code.Trim().ToUpper()
						: UnknownJlptLevel
			})
			.Select(g => new HighErrorQuestionAggregateRow
			{
				BankQuestionId = g.Key.BankQuestionId,
				LevelCode = g.Key.LevelCode,
				TotalAnswers = g.Count(),
				WrongAnswers = g.Count(x => x.IsCorrect == false)
			})
			.Where(x => x.WrongAnswers > 0 && x.TotalAnswers >= minAnswers);
	}

	private static IOrderedQueryable<HighErrorQuestionAggregateRow> ApplyHighErrorSort(
		IQueryable<HighErrorQuestionAggregateRow> query,
		string? sortBy)
	{
		string normalizedSort = (sortBy ?? "errorRate").Trim().ToLowerInvariant();
		return normalizedSort switch
		{
			"wronganswers" => query
				.OrderByDescending(x => x.WrongAnswers)
				.ThenByDescending(x => (double)x.WrongAnswers / x.TotalAnswers)
				.ThenByDescending(x => x.TotalAnswers)
				.ThenBy(x => x.BankQuestionId),
			"totalanswers" => query
				.OrderByDescending(x => x.TotalAnswers)
				.ThenByDescending(x => (double)x.WrongAnswers / x.TotalAnswers)
				.ThenByDescending(x => x.WrongAnswers)
				.ThenBy(x => x.BankQuestionId),
			_ => query
				.OrderByDescending(x => (double)x.WrongAnswers / x.TotalAnswers)
				.ThenByDescending(x => x.WrongAnswers)
				.ThenByDescending(x => x.TotalAnswers)
				.ThenBy(x => x.BankQuestionId),
		};
	}

	private async Task<List<CuratorHighErrorQuestionItemDto>> HydrateHighErrorQuestionItemsAsync(
		DateTimeOffset windowStartUtc,
		IReadOnlyList<HighErrorQuestionAggregateRow> aggregates,
		CancellationToken cancellationToken)
	{
		if (aggregates.Count == 0)
		{
			return [];
		}

		var bankQuestionIds = aggregates
			.Select(x => x.BankQuestionId)
			.Distinct()
			.ToList();

		var metadataById = await _context.BankQuestions
			.AsNoTracking()
			.Where(bq => bankQuestionIds.Contains(bq.Id))
			.Select(bq => new
			{
				bq.Id,
				QuestionTypeCode = bq.QuestionType.Code,
				QuestionTypeName = bq.QuestionType.Name,
				bq.Question,
				Expression = bq.KnowledgeMeaning != null && bq.KnowledgeMeaning.KnowledgeUnit != null
					? bq.KnowledgeMeaning.KnowledgeUnit.Expression
					: null,
				Reading = bq.KnowledgeMeaning != null && bq.KnowledgeMeaning.KnowledgeUnit != null
					? bq.KnowledgeMeaning.KnowledgeUnit.Reading
					: null
			})
			.ToDictionaryAsync(x => x.Id, cancellationToken);

		var distinctLearnersWrongById = await BuildFinalizedAnsweredItemsQuery(windowStartUtc)
			.Where(qai => bankQuestionIds.Contains(qai.Question.BankQuestionId) && qai.IsCorrect == false)
			.Select(qai => new
			{
				qai.Question.BankQuestionId,
				qai.QuizAttempt.UserId
			})
			.Distinct()
			.GroupBy(x => x.BankQuestionId)
			.Select(g => new
			{
				BankQuestionId = g.Key,
				DistinctLearnersWrong = g.Count()
			})
			.ToDictionaryAsync(x => x.BankQuestionId, x => x.DistinctLearnersWrong, cancellationToken);

		var items = new List<CuratorHighErrorQuestionItemDto>(aggregates.Count);
		foreach (var agg in aggregates)
		{
			if (!metadataById.TryGetValue(agg.BankQuestionId, out var meta))
			{
				continue;
			}

			double errorRate = agg.TotalAnswers > 0
				? Math.Round((double)agg.WrongAnswers / agg.TotalAnswers * 100.0, 1)
				: 0.0;

			items.Add(new CuratorHighErrorQuestionItemDto(
				agg.BankQuestionId.Value,
				meta.QuestionTypeCode,
				meta.QuestionTypeName,
				TruncateText(meta.Question, 180),
				meta.Expression,
				meta.Reading,
				agg.LevelCode,
				agg.TotalAnswers,
				agg.WrongAnswers,
				errorRate,
				distinctLearnersWrongById.GetValueOrDefault(agg.BankQuestionId)));
		}

		return items;
	}

	private static List<CuratorLevelErrorCountDto> BuildLevelErrorCounts(
		IReadOnlyDictionary<string, int> countsByLevel)
	{
		var result = CanonicalJlptLevels
			.Select(code => new CuratorLevelErrorCountDto(code, countsByLevel.GetValueOrDefault(code)))
			.ToList();

		int unknownCount = countsByLevel.GetValueOrDefault(UnknownJlptLevel);
		if (unknownCount > 0)
		{
			result.Add(new CuratorLevelErrorCountDto(UnknownJlptLevel, unknownCount));
		}

		return result;
	}

	private static string EscapeLikePattern(string term)
	{
		return term.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
	}

	private async Task<CuratorLearnerActivityAnalyticsDto> GetLearnerActivitySectionAsync(
		DateTimeOffset windowStartUtc,
		CancellationToken cancellationToken)
	{
		// 1. Finished QuizAttempts in period across all learners (aggregated in SQL).
		var attemptStats = await _context.QuizAttempts
			.AsNoTracking()
			.Where(qa => (qa.Status == QuizAttemptStatus.Completed || qa.Status == QuizAttemptStatus.Expired)
				&& (qa.CompletedAt ?? qa.UpdatedAt) >= windowStartUtc)
			.GroupBy(_ => 1)
			.Select(g => new
			{
				CompletedAttempts = g.Count(),
				ActiveLearners = g.Select(qa => qa.UserId).Distinct().Count()
			})
			.FirstOrDefaultAsync(cancellationToken);

		int completedQuizAttempts = attemptStats?.CompletedAttempts ?? 0;
		int activeQuizLearnersCount = attemptStats?.ActiveLearners ?? 0;

		// 2. Per-JLPT-level answered stats & distinct learners aggregated in SQL (Distinct-then-GroupBy avoids correlated subqueries).
		var rawLevelAggregates = await BuildFinalizedAnsweredItemsQuery(windowStartUtc)
			.GroupBy(qai =>
				qai.Question.BankQuestion.KnowledgeMeaning.KnowledgeUnit.ProficiencyLevel != null
				&& CanonicalJlptLevels.Contains(qai.Question.BankQuestion.KnowledgeMeaning.KnowledgeUnit.ProficiencyLevel.Code.Trim().ToUpper())
					? qai.Question.BankQuestion.KnowledgeMeaning.KnowledgeUnit.ProficiencyLevel.Code.Trim().ToUpper()
					: UnknownJlptLevel)
			.Select(g => new
			{
				LevelCode = g.Key,
				AnsweredCount = g.Count(),
				CorrectCount = g.Count(x => x.IsCorrect == true)
			})
			.ToListAsync(cancellationToken);

		var learnersByLevel = await BuildFinalizedAnsweredItemsQuery(windowStartUtc)
			.Select(qai => new
			{
				qai.QuizAttempt.UserId,
				LevelCode = qai.Question.BankQuestion.KnowledgeMeaning.KnowledgeUnit.ProficiencyLevel != null
					&& CanonicalJlptLevels.Contains(qai.Question.BankQuestion.KnowledgeMeaning.KnowledgeUnit.ProficiencyLevel.Code.Trim().ToUpper())
						? qai.Question.BankQuestion.KnowledgeMeaning.KnowledgeUnit.ProficiencyLevel.Code.Trim().ToUpper()
						: UnknownJlptLevel
			})
			.Distinct()
			.GroupBy(x => x.LevelCode)
			.Select(g => new
			{
				LevelCode = g.Key,
				LearnersCount = g.Count()
			})
			.ToDictionaryAsync(x => x.LevelCode, x => x.LearnersCount, StringComparer.OrdinalIgnoreCase, cancellationToken);

		int totalAnsweredItems = rawLevelAggregates.Sum(x => x.AnsweredCount);
		int totalCorrectItems = rawLevelAggregates.Sum(x => x.CorrectCount);
		int totalWrongItems = totalAnsweredItems - totalCorrectItems;
		double avgQuizAccuracyPercent = totalAnsweredItems > 0
			? Math.Round((double)totalCorrectItems / totalAnsweredItems * 100.0, 1)
			: 0.0;

		var levelAggMap = rawLevelAggregates.ToDictionary(x => x.LevelCode, StringComparer.OrdinalIgnoreCase);

		var levelBreakdown = CanonicalJlptLevels
			.Select(levelCode =>
			{
				if (!levelAggMap.TryGetValue(levelCode, out var agg) || agg.AnsweredCount == 0)
				{
					return new CuratorLevelPerformanceDto(levelCode, 0, 0, 0.0, 0);
				}

				double acc = Math.Round((double)agg.CorrectCount / agg.AnsweredCount * 100.0, 1);
				return new CuratorLevelPerformanceDto(
					levelCode,
					agg.AnsweredCount,
					agg.CorrectCount,
					acc,
					learnersByLevel.GetValueOrDefault(levelCode));
			})
			.ToList();

		if (levelAggMap.TryGetValue(UnknownJlptLevel, out var unknownAgg) && unknownAgg.AnsweredCount > 0)
		{
			double unknownAcc = Math.Round((double)unknownAgg.CorrectCount / unknownAgg.AnsweredCount * 100.0, 1);
			levelBreakdown.Add(new CuratorLevelPerformanceDto(
				UnknownJlptLevel,
				unknownAgg.AnsweredCount,
				unknownAgg.CorrectCount,
				unknownAcc,
				learnersByLevel.GetValueOrDefault(UnknownJlptLevel)));
		}

		// 3. High-error BankQuestion counts per level + bounded Top 4 overall & per active level (aggregated in SQL).
		var highErrorAggQuery = BuildHighErrorQuestionAggregatesQuery(windowStartUtc, minAnswers: 1);

		var rawLevelErrorCounts = await highErrorAggQuery
			.GroupBy(x => x.LevelCode)
			.Select(g => new { LevelCode = g.Key, QuestionCount = g.Count() })
			.ToListAsync(cancellationToken);

		var levelErrorCountMap = rawLevelErrorCounts.ToDictionary(
			x => x.LevelCode,
			x => x.QuestionCount,
			StringComparer.OrdinalIgnoreCase);

		int totalHighErrorQuestionsCount = rawLevelErrorCounts.Sum(x => x.QuestionCount);
		var levelErrorCounts = BuildLevelErrorCounts(levelErrorCountMap);

		var previewAggs = new List<HighErrorQuestionAggregateRow>();
		if (totalHighErrorQuestionsCount > 0)
		{
			var topOverall = await ApplyHighErrorSort(highErrorAggQuery, "errorRate")
				.Take(4)
				.ToListAsync(cancellationToken);
			previewAggs.AddRange(topOverall);

			foreach (var levelEntry in levelErrorCounts.Where(l => l.QuestionCount > 0))
			{
				string code = levelEntry.LevelCode;
				var topForLevel = await ApplyHighErrorSort(
						highErrorAggQuery.Where(x => x.LevelCode == code),
						"errorRate")
					.Take(4)
					.ToListAsync(cancellationToken);
				previewAggs.AddRange(topForLevel);
			}
		}

		var distinctPreviewAggs = previewAggs
			.DistinctBy(x => x.BankQuestionId)
			.OrderByDescending(x => (double)x.WrongAnswers / x.TotalAnswers)
			.ThenByDescending(x => x.WrongAnswers)
			.ThenByDescending(x => x.TotalAnswers)
			.ThenBy(x => x.BankQuestionId.Value)
			.ToList();

		var previewHighError = await HydrateHighErrorQuestionItemsAsync(
			windowStartUtc,
			distinctPreviewAggs,
			cancellationToken);

		return new CuratorLearnerActivityAnalyticsDto(
			completedQuizAttempts,
			totalAnsweredItems,
			totalWrongItems,
			avgQuizAccuracyPercent,
			activeQuizLearnersCount,
			totalHighErrorQuestionsCount,
			levelBreakdown,
			levelErrorCounts,
			previewHighError,
			totalCorrectItems);
	}

	public async Task<CuratorHighErrorQuestionsResponseDto> GetHighErrorQuestionsAsync(
		int days,
		TimeZoneInfo timeZone,
		DateTimeOffset utcNow,
		string? level,
		string? questionTypeCode,
		string? search,
		int minAnswers,
		string? sortBy,
		int page,
		int pageSize,
		CancellationToken cancellationToken = default)
	{
		var window = AnalyticsTimeZoneHelper.GetRollingCalendarDayWindow(days, timeZone, null, utcNow);
		var windowStartUtc = window.WindowStartUtc;

		// 1. SQL-aggregated high-error questions filtered by questionTypeCode & search BEFORE level counts.
		var preLevelAggQuery = BuildHighErrorQuestionAggregatesQuery(
			windowStartUtc,
			Math.Max(1, minAnswers),
			questionTypeCode,
			search);

		var rawLevelCounts = await preLevelAggQuery
			.GroupBy(x => x.LevelCode)
			.Select(g => new { LevelCode = g.Key, QuestionCount = g.Count() })
			.ToListAsync(cancellationToken);

		var levelCountMap = rawLevelCounts.ToDictionary(
			x => x.LevelCode,
			x => x.QuestionCount,
			StringComparer.OrdinalIgnoreCase);

		var levelCounts = BuildLevelErrorCounts(levelCountMap);

		// 2. Apply JLPT level filter (including explicit UNKNOWN), sort & paginate in SQL.
		string? normalizedLevel = !string.IsNullOrWhiteSpace(level)
			&& !string.Equals(level, "ALL", StringComparison.OrdinalIgnoreCase)
			? level.Trim().ToUpperInvariant()
			: null;

		var filteredQuery = normalizedLevel != null
			? preLevelAggQuery.Where(x => x.LevelCode == normalizedLevel)
			: preLevelAggQuery;

		int totalCount = normalizedLevel != null
			? levelCountMap.GetValueOrDefault(normalizedLevel)
			: levelCountMap.Values.Sum();
		int totalPages = totalCount > 0 ? (int)Math.Ceiling((double)totalCount / pageSize) : 1;
		int safePage = Math.Clamp(page, 1, totalPages);

		var pagedAggs = totalCount > 0
			? await ApplyHighErrorSort(filteredQuery, sortBy)
				.Skip((safePage - 1) * pageSize)
				.Take(pageSize)
				.ToListAsync(cancellationToken)
			: [];

		var pagedItems = await HydrateHighErrorQuestionItemsAsync(
			windowStartUtc,
			pagedAggs,
			cancellationToken);

		return new CuratorHighErrorQuestionsResponseDto(
			days,
			totalCount,
			safePage,
			pageSize,
			totalPages,
			levelCounts,
			pagedItems,
			window.TimeZoneId,
			window.WindowStartUtc,
			window.WindowEndUtc);
	}
}
