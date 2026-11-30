using MediatR;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Srs.QuestionType;

namespace Rakushu.Application.Usecases.Learning.Srs.QuestionType.UpdateQuestionType;

public sealed record UpdateQuestionTypeCommand(
	Guid QuestionTypeId,
	string Name,
	string? Description,
	int ExpectedDurationSeconds,
	bool IsActive,
	QuestionAnswerMode? AnswerMode = null,
	QuestionSrsStage? SrsStage = null) : IRequest<Result>;
