using FluentValidation;

namespace Rakushu.Application.Usecases.Learning.Srs.QuestionType.DeleteQuestionType;

public sealed class DeleteQuestionTypeValidator : AbstractValidator<DeleteQuestionTypeCommand>
{
	public DeleteQuestionTypeValidator()
	{
		RuleFor(x => x.QuestionTypeId)
			.NotEmpty().WithMessage("Question type ID is required.");
	}
}
