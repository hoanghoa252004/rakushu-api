using Microsoft.EntityFrameworkCore;
using Rakushu.Domain.Entities.Srs.BankQuestion;
using Rakushu.Domain.Entities.Srs.QuestionType;

namespace Rakushu.Persistence.Repositories;

public sealed class QuestionTypeRepository : BaseRepository<QuestionType, QuestionTypeId>, IQuestionTypeRepository
{
	public QuestionTypeRepository(RakushuDbContext context) : base(context) { }

	public async Task<IReadOnlyList<QuestionType>> GetActiveQuestionTypesAsync(CancellationToken cancellationToken = default)
	{
		return await _dbSet
			.AsNoTracking()
			.Where(qt => qt.IsActive)
			.OrderBy(qt => qt.Code)
			.ToListAsync(cancellationToken);
	}

	public async Task<IReadOnlyList<QuestionType>> GetQuestionTypesAsync(
		bool includeInactive = false,
		string? searchTerm = null,
		CancellationToken cancellationToken = default)
	{
		IQueryable<QuestionType> query = _dbSet.AsNoTracking();

		if (!includeInactive)
		{
			query = query.Where(qt => qt.IsActive);
		}

		if (!string.IsNullOrWhiteSpace(searchTerm))
		{
			var pattern = $"%{searchTerm.Trim()}%";
			query = query.Where(qt =>
				EF.Functions.ILike(qt.Code, pattern)
				|| EF.Functions.ILike(qt.Name, pattern)
				|| (qt.Description != null && EF.Functions.ILike(qt.Description, pattern)));
		}

		return await query
			.OrderBy(qt => qt.Code)
			.ToListAsync(cancellationToken);
	}

	public async Task<QuestionType?> GetByCodeAsync(string code, CancellationToken cancellationToken = default)
	{
		if (string.IsNullOrWhiteSpace(code))
		{
			return null;
		}

		var normalized = code.Trim().ToUpperInvariant();
		return await _dbSet
			.FirstOrDefaultAsync(qt => qt.Code == normalized, cancellationToken);
	}

	public async Task<bool> HasBankQuestionsAsync(QuestionTypeId id, CancellationToken cancellationToken = default)
	{
		return await _context.Set<BankQuestion>()
			.AsNoTracking()
			.AnyAsync(q => q.QuestionTypeId == id, cancellationToken);
	}

	public async Task<Dictionary<Guid, int>> GetQuestionCountsByTypeIdsAsync(
		IEnumerable<QuestionTypeId> ids,
		CancellationToken cancellationToken = default)
	{
		var idList = ids.Distinct().ToList();
		if (idList.Count == 0)
		{
			return new Dictionary<Guid, int>();
		}

		var counts = await _context.Set<BankQuestion>()
			.AsNoTracking()
			.Where(q => idList.Contains(q.QuestionTypeId))
			.GroupBy(q => q.QuestionTypeId)
			.Select(g => new { QuestionTypeId = g.Key, Count = g.Count() })
			.ToListAsync(cancellationToken);

		return counts.ToDictionary(x => x.QuestionTypeId.Value, x => x.Count);
	}
}
