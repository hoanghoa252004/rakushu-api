using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Knowledge.KnowledgeMeaning;
using Rakushu.Domain.Entities.Knowledge.KnowledgeUnit;
using Rakushu.Domain.Entities.Srs.BankQuestion;
using BankQuestionEntity = Rakushu.Domain.Entities.Srs.BankQuestion.BankQuestion;
using KnowledgeUnitEntity = Rakushu.Domain.Entities.Knowledge.KnowledgeUnit.KnowledgeUnit;

namespace Rakushu.Application.Usecases.Knowledge.KnowledgeUnit;

internal sealed class KnowledgeUnitActivationService : IKnowledgeUnitActivationService
{
	private readonly IKnowledgeMeaningRepository _meaningRepository;
	private readonly IBankQuestionRepository _bankQuestionRepository;

	public KnowledgeUnitActivationService(
		IKnowledgeMeaningRepository meaningRepository,
		IBankQuestionRepository bankQuestionRepository)
	{
		_meaningRepository = meaningRepository;
		_bankQuestionRepository = bankQuestionRepository;
	}

	public async Task<Result> ValidateCanActivateAsync(
		KnowledgeUnitId unitId,
		CancellationToken cancellationToken = default)
	{
		var meanings = await _meaningRepository.GetByKnowledgeUnitIdAsync(unitId, cancellationToken);
		var activeMeanings = meanings.Where(m => m.IsActive).ToList();

		if (activeMeanings.Count == 0)
		{
			return Result.Failure(KnowledgeUnitErrors.CannotActivateWithoutQuestions);
		}

		var coveredIds = await _bankQuestionRepository.GetMeaningIdsWithUsableQuestionsAsync(
			activeMeanings.Select(m => m.Id),
			cancellationToken);

		if (activeMeanings.Any(m => !coveredIds.Contains(m.Id)))
		{
			return Result.Failure(KnowledgeUnitErrors.CannotActivateWithoutQuestions);
		}

		return Result.Success();
	}

	public async Task<bool> HasUsableQuestionAsync(
		KnowledgeMeaningId meaningId,
		CancellationToken cancellationToken = default)
	{
		return await _bankQuestionRepository.CountUsableQuestionsByMeaningIdAsync(
			meaningId,
			excludeQuestionId: null,
			cancellationToken) > 0;
	}

	public async Task TryAutoActivateForMeaningAsync(
		KnowledgeUnitEntity unit,
		KnowledgeMeaningId newlySatisfiedMeaningId,
		DateTimeOffset now,
		CancellationToken cancellationToken = default)
	{
		if (unit.IsActive)
		{
			return;
		}

		var meanings = await _meaningRepository.GetByKnowledgeUnitIdAsync(unit.Id, cancellationToken);
		var activeMeanings = meanings.Where(m => m.IsActive).ToList();

		if (activeMeanings.Count == 0 || !activeMeanings.Any(m => m.Id == newlySatisfiedMeaningId))
		{
			return;
		}

		// Only check other active meanings in DB; newlySatisfiedMeaningId may be an uncommitted EF Core insert in the active UoW.
		var otherMeaningIds = activeMeanings
			.Where(m => m.Id != newlySatisfiedMeaningId)
			.Select(m => m.Id)
			.ToList();

		if (otherMeaningIds.Count > 0)
		{
			var coveredOtherIds = await _bankQuestionRepository.GetMeaningIdsWithUsableQuestionsAsync(
				otherMeaningIds,
				cancellationToken);

			if (otherMeaningIds.Any(id => !coveredOtherIds.Contains(id)))
			{
				return;
			}
		}

		unit.Activate(now);
	}

	public async Task<Result> ValidateCanDeleteQuestionAsync(
		BankQuestionEntity question,
		CancellationToken cancellationToken = default)
	{
		bool isUsable = question.Status == QuestionStatus.Published
			&& question.IsActive
			&& (question.QuestionType?.IsActive ?? false);

		if (!isUsable)
		{
			return Result.Success();
		}

		if (question.KnowledgeMeaning?.IsActive != true
			|| question.KnowledgeMeaning.KnowledgeUnit?.IsActive != true)
		{
			return Result.Success();
		}

		int remaining = await _bankQuestionRepository.CountUsableQuestionsByMeaningIdAsync(
			question.KnowledgeMeaningId,
			excludeQuestionId: question.Id,
			cancellationToken);

		if (remaining == 0)
		{
			return Result.Failure(BankQuestionErrors.CannotDeleteLastQuestion);
		}

		return Result.Success();
	}

	public void DeactivateIfActive(KnowledgeUnitEntity unit, DateTimeOffset now)
	{
		if (unit.IsActive)
		{
			unit.Deactivate(now);
		}
	}
}
