using MediatR;
using Rakushu.Application.Abstractions.Infrastructure.Clock;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Srs.QuestionType;

namespace Rakushu.Application.Usecases.Learning.Srs.QuestionType.CreateQuestionType;

internal sealed class CreateQuestionTypeHandler : IRequestHandler<CreateQuestionTypeCommand, Result<Guid>>
{
	private readonly IQuestionTypeRepository _questionTypeRepository;
	private readonly IUnitOfWork _unitOfWork;
	private readonly ISystemClock _systemClock;

	public CreateQuestionTypeHandler(
		IQuestionTypeRepository questionTypeRepository,
		IUnitOfWork unitOfWork,
		ISystemClock systemClock)
	{
		_questionTypeRepository = questionTypeRepository;
		_unitOfWork = unitOfWork;
		_systemClock = systemClock;
	}

	public async Task<Result<Guid>> Handle(
		CreateQuestionTypeCommand request,
		CancellationToken cancellationToken)
	{
		return await _unitOfWork.ExecuteAsync(async () =>
		{
			var existing = await _questionTypeRepository.GetByCodeAsync(request.Code, cancellationToken);
			if (existing is not null)
			{
				return Result.Failure<Guid>(QuestionTypeErrors.DuplicateCode);
			}

			var createResult = Domain.Entities.Srs.QuestionType.QuestionType.Create(
				request.Code,
				request.Name,
				request.Description,
				_systemClock.UtcNow,
				request.IsActive,
				request.ExpectedDurationSeconds,
				request.AnswerMode,
				request.SrsStage);

			if (createResult.IsFailure)
			{
				return Result.Failure<Guid>(createResult.Error);
			}

			_questionTypeRepository.Add(createResult.Value);

			return Result.Success(createResult.Value.Id.Value);
		}, cancellationToken);
	}
}
