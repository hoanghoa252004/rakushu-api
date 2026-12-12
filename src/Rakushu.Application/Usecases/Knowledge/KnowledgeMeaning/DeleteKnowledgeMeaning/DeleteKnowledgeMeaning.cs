using MediatR;
using Rakushu.Application.Abstractions.Infrastructure.Clock;
using Rakushu.Application.Usecases.Knowledge.KnowledgeUnit;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Knowledge.KnowledgeMeaning;
using Rakushu.Domain.Entities.Srs.BankQuestion;
using Rakushu.Domain.Entities.Srs.SavedItem;

namespace Rakushu.Application.Usecases.Knowledge.KnowledgeMeaning.DeleteKnowledgeMeaning;

public sealed record DeleteKnowledgeMeaningCommand(Guid KnowledgeMeaningId) : IRequest<Result>;

internal sealed class DeleteKnowledgeMeaningHandler : IRequestHandler<DeleteKnowledgeMeaningCommand, Result>
{
	private readonly IKnowledgeMeaningRepository _repository;
	private readonly ISavedItemRepository _savedItemRepository;
	private readonly IBankQuestionRepository _bankQuestionRepository;
	private readonly IUnitOfWork _unitOfWork;
	private readonly IKnowledgeUnitActivationService _activationService;
	private readonly ISystemClock _systemClock;

	public DeleteKnowledgeMeaningHandler(
		IKnowledgeMeaningRepository repository,
		ISavedItemRepository savedItemRepository,
		IBankQuestionRepository bankQuestionRepository,
		IUnitOfWork unitOfWork,
		IKnowledgeUnitActivationService activationService,
		ISystemClock systemClock)
	{
		_repository = repository;
		_savedItemRepository = savedItemRepository;
		_bankQuestionRepository = bankQuestionRepository;
		_unitOfWork = unitOfWork;
		_activationService = activationService;
		_systemClock = systemClock;
	}

	public async Task<Result> Handle(DeleteKnowledgeMeaningCommand request, CancellationToken cancellationToken)
	{
		return await _unitOfWork.ExecuteAsync(async () =>
		{
			var meaningId = KnowledgeMeaningId.From(request.KnowledgeMeaningId);
			var meaning = await _repository.GetByIdAsync(meaningId, cancellationToken);

			if (meaning is null || !meaning.IsActive)
			{
				return Result.Failure(KnowledgeMeaningErrors.NotFound);
			}

			var now = _systemClock.UtcNow;
			bool isInUse = meaning.LearningUnits.Any()
				|| await _savedItemRepository.HasAnyWithMeaningIdAsync(meaningId, cancellationToken);

			if (isInUse)
			{
				// Case 2: Đã có video gán hoặc có học viên lưu => Xóa mềm để bảo toàn tính toàn vẹn
				meaning.Deactivate();
				_repository.Update(meaning);

				var meaningQuestions = await _bankQuestionRepository.GetAllByMeaningIdAsync(meaningId, cancellationToken);
				foreach (var question in meaningQuestions)
				{
					if (question.Status == QuestionStatus.Draft)
					{
						_bankQuestionRepository.Delete(question);
					}
					else if (question.IsActive)
					{
						question.Deactivate(now);
						_bankQuestionRepository.Update(question);
					}
				}
			}
			else
			{
				// Case 1: Chưa từng ai dùng => Xóa cứng hoàn toàn khỏi cơ sở dữ liệu
				_repository.Delete(meaning);
			}

			if (meaning.KnowledgeUnit is not null && meaning.KnowledgeUnit.IsActive)
			{
				var remainingMeanings = await _repository.GetByKnowledgeUnitIdAsync(meaning.KnowledgeUnitId, cancellationToken);
				if (!remainingMeanings.Any(m => m.Id != meaning.Id && m.IsActive))
				{
					_activationService.DeactivateIfActive(meaning.KnowledgeUnit, now);
				}
			}

			return Result.Success();
		}, cancellationToken);
	}
}
