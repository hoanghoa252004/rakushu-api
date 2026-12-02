using FluentValidation;

namespace Rakushu.Application.Usecases.Learning.Srs.QuestionType.CreateQuestionType;

public sealed class CreateQuestionTypeValidator : AbstractValidator<CreateQuestionTypeCommand>
{
	public CreateQuestionTypeValidator()
	{
		RuleFor(x => x.Code)
			.NotEmpty().WithMessage("Question type code is required.")
			.MaximumLength(50).WithMessage("Question type code must not exceed 50 characters.")
			.Matches("^[A-Za-z0-9_]+$").WithMessage("Question type code may only contain letters, digits, and underscores.");

		RuleFor(x => x.Name)
			.NotEmpty().WithMessage("Question type name is required.")
			.MaximumLength(100).WithMessage("Question type name must not exceed 100 characters.");

		RuleFor(x => x.Description)
			.MaximumLength(500).WithMessage("Question type description must not exceed 500 characters.")
			.When(x => !string.IsNullOrWhiteSpace(x.Description));

		RuleFor(x => x.ExpectedDurationSeconds)
			.InclusiveBetween(1, 600).WithMessage("Expected duration must be between 1 and 600 seconds.");

		RuleFor(x => x.AnswerMode)
			.IsInEnum().WithMessage("Answer mode must be MultipleChoice or Typing.");

		RuleFor(x => x.SrsStage)
			.IsInEnum().WithMessage("SRS stage must be Recognition, Contextual, or Production.");
	}
}
