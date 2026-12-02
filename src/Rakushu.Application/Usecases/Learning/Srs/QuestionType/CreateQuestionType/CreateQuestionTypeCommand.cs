using MediatR;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Srs.QuestionType;

namespace Rakushu.Application.Usecases.Learning.Srs.QuestionType.CreateQuestionType;

public sealed record CreateQuestionTypeCommand(
	string Code,
	string Name,
	string? Description = null,
	int ExpectedDurationSeconds = 15,
	bool IsActive = true,
	QuestionAnswerMode AnswerMode = QuestionAnswerMode.MultipleChoice,
	QuestionSrsStage SrsStage = QuestionSrsStage.Recognition) : IRequest<Result<Guid>>;
