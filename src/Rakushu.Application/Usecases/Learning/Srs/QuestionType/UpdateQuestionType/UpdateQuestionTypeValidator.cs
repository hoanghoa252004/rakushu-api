using FluentValidation;

namespace Rakushu.Application.Usecases.Learning.Srs.QuestionType.UpdateQuestionType;

public sealed class UpdateQuestionTypeValidator : AbstractValidator<UpdateQuestionTypeCommand>
{
	public UpdateQuestionTypeValidator()
	{
		RuleFor(x => x.QuestionTypeId)
			.NotEmpty().WithMessage("Question type ID is required.");

		RuleFor(x => x.Name)
			.NotEmpty().WithMessage("Question type name is required.")
			.MaximumLength(100).WithMessage("Question type name must not exceed 100 characters.");

		RuleFor(x => x.Description)
			.MaximumLength(500).WithMessage("Question type description must not exceed 500 characters.")
			.When(x => !string.IsNullOrWhiteSpace(x.Description));

		RuleFor(x => x.ExpectedDurationSeconds)
			.InclusiveBetween(1, 600).WithMessage("Expected duration must be between 1 and 600 seconds.");

		RuleFor(x => x.AnswerMode)
			.IsInEnum().WithMessage("Answer mode must be MultipleChoice or Typing.")
			.When(x => x.AnswerMode.HasValue);

		RuleFor(x => x.SrsStage)
			.IsInEnum().WithMessage("SRS stage must be Recognition, Contextual, or Production.")
			.When(x => x.SrsStage.HasValue);
	}
}
