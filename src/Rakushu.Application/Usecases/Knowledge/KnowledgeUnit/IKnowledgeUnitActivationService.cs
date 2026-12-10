using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Knowledge.KnowledgeMeaning;
using Rakushu.Domain.Entities.Knowledge.KnowledgeUnit;
using BankQuestionEntity = Rakushu.Domain.Entities.Srs.BankQuestion.BankQuestion;
using KnowledgeUnitEntity = Rakushu.Domain.Entities.Knowledge.KnowledgeUnit.KnowledgeUnit;

namespace Rakushu.Application.Usecases.Knowledge.KnowledgeUnit;

public interface IKnowledgeUnitActivationService
{
	Task<Result> ValidateCanActivateAsync(KnowledgeUnitId unitId, CancellationToken cancellationToken = default);

	Task<bool> HasUsableQuestionAsync(KnowledgeMeaningId meaningId, CancellationToken cancellationToken = default);

	Task TryAutoActivateForMeaningAsync(
		KnowledgeUnitEntity unit,
		KnowledgeMeaningId newlySatisfiedMeaningId,
		DateTimeOffset now,
		CancellationToken cancellationToken = default);

	Task<Result> ValidateCanDeleteQuestionAsync(
		BankQuestionEntity question,
		CancellationToken cancellationToken = default);

	void DeactivateIfActive(KnowledgeUnitEntity unit, DateTimeOffset now);
}
