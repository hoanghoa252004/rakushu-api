using Microsoft.EntityFrameworkCore;
using Rakushu.Domain.Entities.Curation.Report;
using Rakushu.Domain.Entities.Knowledge.KnowledgeMeaning;
using Rakushu.Domain.Entities.Srs.BankQuestion;
using Rakushu.Domain.Entities.Srs.QuestionType;

namespace Rakushu.Persistence.Repositories;

public sealed class BankQuestionRepository : BaseRepository<BankQuestion, BankQuestionId>, IBankQuestionRepository
{
	public BankQuestionRepository(RakushuDbContext context) : base(context)
	{
	}

	public async Task<BankQuestion?> GetByIdWithDetailsAsync(
		BankQuestionId id,
		CancellationToken cancellationToken = default)
	{
		return await _context.BankQuestions
			.Include(bq => bq.QuestionType)
			.Include(bq => bq.KnowledgeMeaning)
				.ThenInclude(km => km.KnowledgeUnit)
			.FirstOrDefaultAsync(bq => bq.Id == id, cancellationToken);
	}

	public async Task<bool> HasCurationReferencesAsync(
		BankQuestionId id,
		CancellationToken cancellationToken = default)
	{
		var targetId = id.Value;
		var hasIssueDetails = await _context.IssueDetails
			.AnyAsync(d => d.TargetType == TargetType.BankQuestion && d.TargetId == targetId, cancellationToken);
		if (hasIssueDetails)
			return true;

		return await _context.Reports
			.AnyAsync(r => r.TargetType == TargetType.BankQuestion && r.TargetId == targetId, cancellationToken);
	}

	public async Task<bool> QuestionTypeExistsAsync(
		Guid questionTypeId,
		CancellationToken cancellationToken = default)
	{
		var id = QuestionTypeId.From(questionTypeId);
		return await _context.QuestionTypes
			.AnyAsync(qt => qt.Id == id, cancellationToken);
	}

	public async Task<QuestionType?> GetQuestionTypeByIdAsync(
		Guid questionTypeId,
		CancellationToken cancellationToken = default)
	{
		var id = QuestionTypeId.From(questionTypeId);
		return await _context.QuestionTypes
			.AsNoTracking()
			.FirstOrDefaultAsync(qt => qt.Id == id, cancellationToken);
	}

	public async Task<IReadOnlyList<BankQuestion>> GetByMeaningIdsAsync(
		IEnumerable<KnowledgeMeaningId> meaningIds,
		CancellationToken cancellationToken = default)
	{
		var idList = meaningIds.ToList();
		return await _context.BankQuestions
			.Include(bq => bq.QuestionType)
			.Include(bq => bq.KnowledgeMeaning)
			.Where(bq => idList.Contains(bq.KnowledgeMeaningId)
				&& bq.IsActive
				&& bq.Status == QuestionStatus.Published
				&& bq.QuestionType.IsActive
				&& bq.KnowledgeMeaning.IsActive)
			.ToListAsync(cancellationToken);
	}

	public async Task<IReadOnlyList<BankQuestion>> GetActiveByMeaningIdAsync(
		KnowledgeMeaningId meaningId,
		CancellationToken cancellationToken = default)
	{
		return await _context.BankQuestions
			.Include(bq => bq.QuestionType)
			.Include(bq => bq.KnowledgeMeaning)
			.Where(bq => bq.KnowledgeMeaningId == meaningId
				&& bq.IsActive
				&& bq.Status == QuestionStatus.Published
				&& bq.QuestionType.IsActive
				&& bq.KnowledgeMeaning.IsActive)
			.ToListAsync(cancellationToken);
	}

	public async Task<IReadOnlyList<BankQuestion>> GetAllByMeaningIdAsync(
		KnowledgeMeaningId meaningId,
		CancellationToken cancellationToken = default)
	{
		return await _context.BankQuestions
			.Where(bq => bq.KnowledgeMeaningId == meaningId)
			.ToListAsync(cancellationToken);
	}

	public async Task<(IReadOnlyList<BankQuestion> Items, int TotalCount)> GetQuestionsAsync(
		KnowledgeMeaningId? meaningId = null,
		Guid? questionTypeId = null,
		bool? isActive = null,
		QuestionStatus? status = null,
		QuestionSourceType? sourceType = null,
		int page = 1,
		int pageSize = 20,
		CancellationToken cancellationToken = default)
	{
		var query = _context.BankQuestions
			.Include(bq => bq.QuestionType)
			.Include(bq => bq.KnowledgeMeaning)
				.ThenInclude(km => km.KnowledgeUnit)
			.Where(bq => bq.KnowledgeMeaning.IsActive)
			.AsQueryable();

		if (meaningId is not null)
		{
			query = query.Where(bq => bq.KnowledgeMeaningId == meaningId);
		}

		if (questionTypeId.HasValue)
		{
			var targetTypeId = QuestionTypeId.From(questionTypeId.Value);
			query = query.Where(bq => bq.QuestionTypeId == targetTypeId);
		}

		if (status.HasValue)
		{
			query = query.Where(bq => bq.Status == status.Value);
		}

		if (sourceType.HasValue)
		{
			query = query.Where(bq => bq.SourceType == sourceType.Value);
		}

		if (isActive.HasValue)
		{
			query = query.Where(bq => bq.IsActive == isActive.Value);
		}
		else
		{
			// Exclude soft-deleted (Published && !IsActive) questions by default; keep Draft and active Published questions.
			query = query.Where(bq => bq.Status == QuestionStatus.Draft || bq.IsActive);
		}

		int totalCount = await query.CountAsync(cancellationToken);

		var items = await query
			.OrderByDescending(bq => bq.CreatedAt)
			.Skip((page - 1) * pageSize)
			.Take(pageSize)
			.ToListAsync(cancellationToken);

		return (items, totalCount);
	}

	public async Task<(IReadOnlyList<BankQuestion> Items, int TotalCount)> GetReviewQueueAsync(
		QuestionStatus? status = QuestionStatus.Draft,
		QuestionSourceType? sourceType = null,
		string? level = null,
		string? questionTypeCode = null,
		string? mediaType = null,
		string? search = null,
		int page = 1,
		int pageSize = 20,
		CancellationToken cancellationToken = default)
	{
		var query = _context.BankQuestions
			.AsNoTracking()
			.Include(bq => bq.QuestionType)
			.Include(bq => bq.KnowledgeMeaning)
				.ThenInclude(km => km.KnowledgeUnit)
					.ThenInclude(ku => ku.ProficiencyLevel)
			.AsQueryable();

		// Always exclude soft-deleted (Published && !IsActive) questions and inactive meanings from the review queue.
		query = query.Where(bq =>
			bq.KnowledgeMeaning.IsActive
			&& (bq.Status == QuestionStatus.Draft || bq.IsActive));

		if (status.HasValue)
		{
			query = query.Where(bq => bq.Status == status.Value);
		}

		if (sourceType.HasValue)
		{
			query = query.Where(bq => bq.SourceType == sourceType.Value);
		}

		if (!string.IsNullOrWhiteSpace(level) && !string.Equals(level.Trim(), "ALL", StringComparison.OrdinalIgnoreCase))
		{
			string normalizedLevel = level.Trim().ToUpperInvariant();
			query = query.Where(bq =>
				bq.KnowledgeMeaning.KnowledgeUnit.ProficiencyLevel != null
				&& EF.Functions.ILike(bq.KnowledgeMeaning.KnowledgeUnit.ProficiencyLevel.Code, normalizedLevel));
		}

		if (!string.IsNullOrWhiteSpace(questionTypeCode) && !string.Equals(questionTypeCode.Trim(), "ALL", StringComparison.OrdinalIgnoreCase))
		{
			string normalizedType = questionTypeCode.Trim();
			query = query.Where(bq =>
				bq.QuestionType != null
				&& EF.Functions.ILike(bq.QuestionType.Code, normalizedType));
		}

		if (!string.IsNullOrWhiteSpace(mediaType) && !string.Equals(mediaType.Trim(), "ALL", StringComparison.OrdinalIgnoreCase))
		{
			string normalizedMedia = mediaType.Trim().ToUpperInvariant();
			query = normalizedMedia switch
			{
				"VIDEO" => query.Where(bq => bq.QuestionType != null && EF.Functions.ILike(bq.QuestionType.Code, QuestionMediaHelper.VideoClozeCode)),
				"AUDIO" => query.Where(bq => bq.QuestionType != null && EF.Functions.ILike(bq.QuestionType.Code, QuestionMediaHelper.AudioDictationCode)),
				"NONE" => query.Where(bq => bq.QuestionType == null || (!EF.Functions.ILike(bq.QuestionType.Code, QuestionMediaHelper.VideoClozeCode) && !EF.Functions.ILike(bq.QuestionType.Code, QuestionMediaHelper.AudioDictationCode))),
				_ => query.Where(_ => false)
			};
		}

		if (!string.IsNullOrWhiteSpace(search))
		{
			string pattern = $"%{search.Trim()}%";
			query = query.Where(bq =>
				EF.Functions.ILike(bq.Question, pattern)
				|| EF.Functions.ILike(bq.KnowledgeMeaning.KnowledgeUnit.Expression, pattern)
				|| (bq.KnowledgeMeaning.KnowledgeUnit.Reading != null && EF.Functions.ILike(bq.KnowledgeMeaning.KnowledgeUnit.Reading, pattern))
				|| EF.Functions.ILike(bq.KnowledgeMeaning.Meaning, pattern));
		}

		int totalCount = await query.CountAsync(cancellationToken);
		int totalPages = totalCount > 0 ? (int)Math.Ceiling((double)totalCount / pageSize) : 1;
		int safePage = Math.Clamp(page, 1, totalPages);

		var items = await query
			.OrderByDescending(bq => bq.CreatedAt)
			.Skip((safePage - 1) * pageSize)
			.Take(pageSize)
			.ToListAsync(cancellationToken);

		return (items, totalCount);
	}

	public async Task<IReadOnlyList<string>> GetRandomDistractorMeaningsAsync(
		IEnumerable<KnowledgeMeaningId> excludeMeaningIds,
		int count,
		CancellationToken cancellationToken = default)
	{
		if (count <= 0)
		{
			return [];
		}

		var excludeList = excludeMeaningIds.ToList();

		var meanings = await _context.KnowledgeMeanings
			.AsNoTracking()
			.Where(km => km.IsActive
				&& !excludeList.Contains(km.Id)
				&& !string.IsNullOrWhiteSpace(km.Meaning))
			.Select(km => km.Meaning)
			.Distinct()
			.Take(count * 4)
			.ToListAsync(cancellationToken);

		return meanings.OrderBy(_ => Random.Shared.Next()).Take(count).ToList();
	}

	public async Task<bool> HasBeenUsedInQuizAsync(
		BankQuestionId id,
		CancellationToken cancellationToken = default)
	{
		return await _context.Questions
			.AnyAsync(qi => qi.BankQuestionId == id, cancellationToken);
	}

	public async Task<bool> ExistsDuplicateAsync(
		KnowledgeMeaningId meaningId,
		Guid questionTypeId,
		string questionText,
		BankQuestionId? excludeId = null,
		CancellationToken cancellationToken = default)
	{
		var typedQuestionTypeId = QuestionTypeId.From(questionTypeId);
		var trimmedText = questionText.Trim();

		var query = _context.BankQuestions
			.Where(bq =>
				bq.KnowledgeMeaningId == meaningId &&
				bq.QuestionTypeId == typedQuestionTypeId &&
				bq.Question == trimmedText &&
				bq.IsActive);

		if (excludeId != null)
		{
			query = query.Where(bq => bq.Id != excludeId);
		}

		return await query.AnyAsync(cancellationToken);
	}

	public async Task<BankQuestion?> FindDuplicateAsync(
		KnowledgeMeaningId meaningId,
		Guid questionTypeId,
		string questionText,
		CancellationToken cancellationToken = default)
	{
		var typedQuestionTypeId = QuestionTypeId.From(questionTypeId);
		var trimmedText = questionText.Trim();

		return await _context.BankQuestions
			.FirstOrDefaultAsync(bq =>
				bq.KnowledgeMeaningId == meaningId &&
				bq.QuestionTypeId == typedQuestionTypeId &&
				bq.Question == trimmedText,
				cancellationToken);
	}

	public async Task<bool> HasDraftOrPublishedQuestionAsync(
		KnowledgeMeaningId meaningId,
		CancellationToken cancellationToken = default)
	{
		return await _context.BankQuestions
			.AnyAsync(bq => bq.KnowledgeMeaningId == meaningId &&
				(bq.Status == QuestionStatus.Draft || (bq.Status == QuestionStatus.Published && bq.IsActive)),
				cancellationToken);
	}

	public async Task<QuestionTypeId?> GetQuestionTypeIdByCodeAsync(
		string code,
		CancellationToken cancellationToken = default)
	{
		var normalizedCode = code.Trim().ToUpperInvariant();
		var type = await _context.QuestionTypes
			.FirstOrDefaultAsync(qt => qt.Code == normalizedCode && qt.IsActive, cancellationToken);

		return type?.Id;
	}

	public async Task<QuestionTypeId> GetDefaultQuestionTypeIdAsync(
		CancellationToken cancellationToken = default)
	{
		var type = await _context.QuestionTypes
			.FirstOrDefaultAsync(qt => qt.IsActive, cancellationToken);

		return type?.Id ?? QuestionTypeId.Create();
	}

	public async Task<IReadOnlyList<KnowledgeMeaning>> GetMeaningsNeedingDraftQuestionsAsync(
		int limit,
		CancellationToken cancellationToken = default)
	{
		var meaningIdsWithQuestions = _context.BankQuestions
			.Where(bq => bq.Status == QuestionStatus.Draft || (bq.Status == QuestionStatus.Published && bq.IsActive))
			.Select(bq => bq.KnowledgeMeaningId);

		return await _context.SavedItems
			.Where(si => si.IsActive && !meaningIdsWithQuestions.Contains(si.KnowledgeMeaningId))
			.Select(si => si.KnowledgeMeaningId)
			.Distinct()
			.Join(
				_context.KnowledgeMeanings
					.Include(km => km.KnowledgeUnit)
					.Where(km => km.IsActive),
				id => id,
				km => km.Id,
				(id, km) => km)
			.Take(limit)
			.ToListAsync(cancellationToken);
	}

	public async Task<int> CountUsableQuestionsByMeaningIdAsync(
		KnowledgeMeaningId meaningId,
		BankQuestionId? excludeQuestionId = null,
		CancellationToken cancellationToken = default)
	{
		var query = _context.BankQuestions
			.Where(bq => bq.KnowledgeMeaningId == meaningId
				&& bq.Status == QuestionStatus.Published
				&& bq.IsActive
				&& bq.QuestionType.IsActive
				&& bq.KnowledgeMeaning.IsActive);

		if (excludeQuestionId is not null)
		{
			query = query.Where(bq => bq.Id != excludeQuestionId);
		}

		return await query.CountAsync(cancellationToken);
	}

	public async Task<IReadOnlySet<KnowledgeMeaningId>> GetMeaningIdsWithUsableQuestionsAsync(
		IEnumerable<KnowledgeMeaningId> meaningIds,
		CancellationToken cancellationToken = default)
	{
		var idList = meaningIds.Distinct().ToList();
		if (idList.Count == 0)
		{
			return new HashSet<KnowledgeMeaningId>();
		}

		var coveredIds = await _context.BankQuestions
			.AsNoTracking()
			.Where(bq => idList.Contains(bq.KnowledgeMeaningId)
				&& bq.Status == QuestionStatus.Published
				&& bq.IsActive
				&& bq.QuestionType.IsActive
				&& bq.KnowledgeMeaning.IsActive)
			.Select(bq => bq.KnowledgeMeaningId)
			.Distinct()
			.ToListAsync(cancellationToken);

		return coveredIds.ToHashSet();
	}
}
