using Microsoft.EntityFrameworkCore;
using Rakushu.Application.Usecases.Analytics.Curator;

namespace Rakushu.Persistence.Queries;

internal sealed partial class CuratorAnalyticsQueryService
{
	private async Task<CuratorQuestionBankAnalyticsDto> GetQuestionBankSectionAsync(
		DateTimeOffset windowStartUtc,
		CancellationToken cancellationToken)
	{
		// 1. All canonical question types so zero-count types still render deterministically.
		var questionTypes = await _context.QuestionTypes
			.AsNoTracking()
			.OrderBy(qt => qt.Code)
			.Select(qt => new
			{
				qt.Id,
				qt.Code,
				qt.Name
			})
			.ToListAsync(cancellationToken);

		// 2. Single aggregate GROUP BY across (QuestionTypeId, IsActive).
		var questionGroups = await _context.BankQuestions
			.AsNoTracking()
			.Where(q => q.KnowledgeMeaning.IsActive)
			.GroupBy(q => new
			{
				q.QuestionTypeId,
				QuestionTypeCode = q.QuestionType != null ? q.QuestionType.Code : null,
				q.IsActive
			})
			.Select(g => new
			{
				g.Key.QuestionTypeId,
				g.Key.QuestionTypeCode,
				g.Key.IsActive,
				Count = g.Count()
			})
			.ToListAsync(cancellationToken);

		int totalQuestions = 0;
		int inactiveCount = 0;
		int withAudioCount = 0;
		int withVideoCount = 0;
		int withImageCount = 0;
		int textOnlyCount = 0;

		var countByType = new Dictionary<Guid, int>();

		foreach (var group in questionGroups)
		{
			if (!group.IsActive)
			{
				inactiveCount += group.Count;
				continue;
			}

			var typeId = group.QuestionTypeId.Value;
			totalQuestions += group.Count;
			countByType[typeId] = countByType.GetValueOrDefault(typeId) + group.Count;

			var mediaType = Rakushu.Domain.Entities.Srs.BankQuestion.QuestionMediaHelper.ResolveMediaType(group.QuestionTypeCode);
			switch (mediaType)
			{
				case "AUDIO":
					withAudioCount += group.Count;
					break;
				case "VIDEO":
					withVideoCount += group.Count;
					break;
				case "IMAGE":
					withImageCount += group.Count;
					break;
				default:
					textOnlyCount += group.Count;
					break;
			}
		}

		// 3. Period activity counts (exclude soft-deleted !IsActive and inactive meanings).
		int periodCreatedCount = await _context.BankQuestions
			.AsNoTracking()
			.CountAsync(
				q => q.KnowledgeMeaning.IsActive
					&& q.IsActive
					&& q.CreatedAt >= windowStartUtc,
				cancellationToken);

		var typeDistribution = questionTypes.Select(qt =>
		{
			int count = countByType.GetValueOrDefault(qt.Id.Value);
			double percentage = totalQuestions > 0
				? Math.Round((double)count / totalQuestions * 100.0, 1)
				: 0.0;

			return new CuratorQuestionTypeBreakdownDto(
				qt.Id.Value,
				qt.Code,
				qt.Name,
				count,
				percentage);
		}).OrderByDescending(x => x.TotalCount).ThenBy(x => x.Code).ToList();

		// 4. Recent active questions (max 6, most recently updated/created first).
		var recentQuestionsRaw = await _context.BankQuestions
			.AsNoTracking()
			.Where(q => q.IsActive && q.KnowledgeMeaning.IsActive)
			.OrderByDescending(q => q.UpdatedAt)
			.ThenByDescending(q => q.CreatedAt)
			.Take(PriorityQueueLimit)
			.Select(q => new
			{
				q.Id,
				QuestionTypeCode = q.QuestionType.Code,
				QuestionTypeName = q.QuestionType.Name,
				q.Question,
				KnowledgeUnitExpression = q.KnowledgeMeaning != null && q.KnowledgeMeaning.KnowledgeUnit != null
					? q.KnowledgeMeaning.KnowledgeUnit.Expression
					: null,
				JlptLevel = q.KnowledgeMeaning != null
					&& q.KnowledgeMeaning.KnowledgeUnit != null
					&& q.KnowledgeMeaning.KnowledgeUnit.ProficiencyLevel != null
					? q.KnowledgeMeaning.KnowledgeUnit.ProficiencyLevel.Code
					: null,
				q.CreatedAt
			})
			.ToListAsync(cancellationToken);

		var recentQuestions = recentQuestionsRaw.Select(q => new CuratorRecentQuestionItemDto(
			q.Id.Value,
			q.QuestionTypeCode,
			q.QuestionTypeName,
			TruncateText(q.Question, 140),
			q.KnowledgeUnitExpression,
			Rakushu.Domain.Entities.Srs.BankQuestion.QuestionMediaHelper.ResolveMediaType(q.QuestionTypeCode),
			q.CreatedAt,
			string.IsNullOrWhiteSpace(q.JlptLevel) ? null : q.JlptLevel.Trim().ToUpperInvariant())).ToList();

		int mediaCount = withAudioCount + withVideoCount + withImageCount;
		double mediaRatePercent = totalQuestions > 0
			? Math.Round((double)mediaCount / totalQuestions * 100.0, 1)
			: 0.0;

		return new CuratorQuestionBankAnalyticsDto(
			totalQuestions,
			inactiveCount,
			mediaCount,
			withAudioCount,
			withVideoCount,
			withImageCount,
			textOnlyCount,
			periodCreatedCount,
			typeDistribution,
			recentQuestions,
			mediaRatePercent);
	}
}
