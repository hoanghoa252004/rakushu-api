using MediatR;
using Rakushu.Application.Abstractions.Infrastructure.Clock;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Srs.QuestionType;

namespace Rakushu.Application.Usecases.Learning.Srs.QuestionType.UpdateQuestionType;

internal sealed class UpdateQuestionTypeHandler : IRequestHandler<UpdateQuestionTypeCommand, Result>
{
	private readonly IQuestionTypeRepository _questionTypeRepository;
	private readonly IUnitOfWork _unitOfWork;
	private readonly ISystemClock _systemClock;

	public UpdateQuestionTypeHandler(
		IQuestionTypeRepository questionTypeRepository,
		IUnitOfWork unitOfWork,
		ISystemClock systemClock)
	{
		_questionTypeRepository = questionTypeRepository;
		_unitOfWork = unitOfWork;
		_systemClock = systemClock;
	}

	public async Task<Result> Handle(
		UpdateQuestionTypeCommand request,
		CancellationToken cancellationToken)
	{
		return await _unitOfWork.ExecuteAsync(async () =>
		{
			var questionType = await _questionTypeRepository.GetByIdAsync(
				QuestionTypeId.From(request.QuestionTypeId),
				cancellationToken);

			if (questionType is null)
			{
				return Result.Failure(QuestionTypeErrors.NotFound);
			}

			if (request.AnswerMode.HasValue
				&& request.AnswerMode.Value != questionType.AnswerMode
				&& await _questionTypeRepository.HasBankQuestionsAsync(questionType.Id, cancellationToken))
			{
				return Result.Failure(QuestionTypeErrors.AnswerModeInUse);
			}

			var updateResult = questionType.Update(
				request.Name,
				request.Description,
				request.ExpectedDurationSeconds,
				request.IsActive,
				_systemClock.UtcNow,
				request.AnswerMode,
				request.SrsStage);

			if (updateResult.IsFailure)
			{
				return updateResult;
			}

			_questionTypeRepository.Update(questionType);
			return Result.Success();
		}, cancellationToken);
	}
}
