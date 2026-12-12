using MediatR;
using Rakushu.Application.Abstractions.Infrastructure.Clock;
using Rakushu.Application.Usecases.Knowledge.KnowledgeUnit;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Srs.BankQuestion;

namespace Rakushu.Application.Usecases.Learning.Srs.BankQuestion.ApproveQuestion;

internal sealed class ApproveQuestionHandler : IRequestHandler<ApproveQuestionCommand, Result>
{
	private readonly IBankQuestionRepository _bankQuestionRepository;
	private readonly ISystemClock _systemClock;
	private readonly IUnitOfWork _unitOfWork;
	private readonly IKnowledgeUnitActivationService _activationService;

	public ApproveQuestionHandler(
		IBankQuestionRepository bankQuestionRepository,
		ISystemClock systemClock,
		IUnitOfWork unitOfWork,
		IKnowledgeUnitActivationService activationService)
	{
		_bankQuestionRepository = bankQuestionRepository;
		_systemClock = systemClock;
		_unitOfWork = unitOfWork;
		_activationService = activationService;
	}

	public async Task<Result> Handle(
		ApproveQuestionCommand request,
		CancellationToken cancellationToken)
	{
		return await _unitOfWork.ExecuteAsync(async () =>
		{
			var questionId = BankQuestionId.From(request.Id);
			var question = await _bankQuestionRepository.GetByIdWithDetailsAsync(questionId, cancellationToken);
			if (question is null)
			{
				return Result.Failure(BankQuestionErrors.NotFound);
			}

			// Không cho phép duyệt/hồi sinh câu hỏi đã xóa mềm (Published && !IsActive)
			if (question.Status == QuestionStatus.Published && !question.IsActive)
			{
				return Result.Failure(BankQuestionErrors.AlreadyArchived);
			}

			bool wasDraft = question.Status == QuestionStatus.Draft;
			bool hadUsableBefore = wasDraft
				&& await _activationService.HasUsableQuestionAsync(question.KnowledgeMeaningId, cancellationToken);

			var now = _systemClock.UtcNow;
			question.Publish(now);
			_bankQuestionRepository.Update(question);

			if (wasDraft
				&& !hadUsableBefore
				&& (question.QuestionType?.IsActive ?? false)
				&& question.KnowledgeMeaning?.KnowledgeUnit is not null)
			{
				await _activationService.TryAutoActivateForMeaningAsync(
					question.KnowledgeMeaning.KnowledgeUnit,
					question.KnowledgeMeaningId,
					now,
					cancellationToken);
			}

			return Result.Success();
		}, cancellationToken);
	}
}
