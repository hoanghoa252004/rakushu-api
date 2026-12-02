using MediatR;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Srs.QuestionType;

namespace Rakushu.Application.Usecases.Learning.Srs.QuestionType.DeleteQuestionType;

internal sealed class DeleteQuestionTypeHandler : IRequestHandler<DeleteQuestionTypeCommand, Result>
{
	private readonly IQuestionTypeRepository _questionTypeRepository;
	private readonly IUnitOfWork _unitOfWork;

	public DeleteQuestionTypeHandler(
		IQuestionTypeRepository questionTypeRepository,
		IUnitOfWork unitOfWork)
	{
		_questionTypeRepository = questionTypeRepository;
		_unitOfWork = unitOfWork;
	}

	public async Task<Result> Handle(
		DeleteQuestionTypeCommand request,
		CancellationToken cancellationToken)
	{
		return await _unitOfWork.ExecuteAsync(async () =>
		{
			var questionTypeId = QuestionTypeId.From(request.QuestionTypeId);
			var questionType = await _questionTypeRepository.GetByIdAsync(questionTypeId, cancellationToken);
			if (questionType is null)
			{
				return Result.Failure(QuestionTypeErrors.NotFound);
			}

			if (await _questionTypeRepository.HasBankQuestionsAsync(questionTypeId, cancellationToken))
			{
				return Result.Failure(QuestionTypeErrors.IsInUse);
			}

			_questionTypeRepository.Delete(questionType);

			return Result.Success();
		}, cancellationToken);
	}
}
