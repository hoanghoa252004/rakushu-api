using MediatR;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Srs.QuestionType;

namespace Rakushu.Application.Usecases.Learning.Srs.QuestionType.GetQuestionTypeById;

internal sealed class GetQuestionTypeByIdHandler : IRequestHandler<GetQuestionTypeByIdQuery, Result<QuestionTypeDto>>
{
	private readonly IQuestionTypeRepository _questionTypeRepository;

	public GetQuestionTypeByIdHandler(IQuestionTypeRepository questionTypeRepository)
	{
		_questionTypeRepository = questionTypeRepository;
	}

	public async Task<Result<QuestionTypeDto>> Handle(
		GetQuestionTypeByIdQuery request,
		CancellationToken cancellationToken)
	{
		var questionTypeId = QuestionTypeId.From(request.QuestionTypeId);
		var questionType = await _questionTypeRepository.GetByIdAsync(questionTypeId, cancellationToken);
		if (questionType is null)
		{
			return Result.Failure<QuestionTypeDto>(QuestionTypeErrors.NotFound);
		}

		var counts = await _questionTypeRepository.GetQuestionCountsByTypeIdsAsync(
			new[] { questionType.Id },
			cancellationToken);

		return Result.Success(new QuestionTypeDto(
			questionType.Id.Value,
			questionType.Code,
			questionType.Name,
			questionType.Description,
			questionType.ExpectedDurationSeconds,
			questionType.IsActive,
			counts.GetValueOrDefault(questionType.Id.Value, 0),
			questionType.CreatedAt,
			questionType.UpdatedAt,
			questionType.AnswerMode,
			questionType.SrsStage));
	}
}
