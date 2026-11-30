using Rakushu.Domain.Entities.Srs.QuestionType;

namespace Rakushu.Application.Usecases.Learning.Srs.QuestionType;

public sealed record QuestionTypeDto(
	Guid Id,
	string Code,
	string Name,
	string? Description,
	int ExpectedDurationSeconds,
	bool IsActive,
	int QuestionCount = 0,
	DateTimeOffset? CreatedAt = null,
	DateTimeOffset? UpdatedAt = null,
	QuestionAnswerMode AnswerMode = QuestionAnswerMode.MultipleChoice,
	QuestionSrsStage SrsStage = QuestionSrsStage.Recognition);
