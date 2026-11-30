using Rakushu.Domain.Common.Contract;

namespace Rakushu.Domain.Entities.Srs.QuestionType;

public interface IQuestionTypeRepository : IBaseRepository<QuestionType, QuestionTypeId>
{
	Task<IReadOnlyList<QuestionType>> GetActiveQuestionTypesAsync(CancellationToken cancellationToken = default);

	Task<IReadOnlyList<QuestionType>> GetQuestionTypesAsync(
		bool includeInactive = false,
		string? searchTerm = null,
		CancellationToken cancellationToken = default);

	Task<QuestionType?> GetByCodeAsync(string code, CancellationToken cancellationToken = default);

	Task<bool> HasBankQuestionsAsync(QuestionTypeId id, CancellationToken cancellationToken = default);

	Task<Dictionary<Guid, int>> GetQuestionCountsByTypeIdsAsync(
		IEnumerable<QuestionTypeId> ids,
		CancellationToken cancellationToken = default);
}
