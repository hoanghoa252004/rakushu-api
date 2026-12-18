using FluentValidation;

namespace Rakushu.Application.Usecases.Analytics.Learner.GetQuizDiagnostics;

internal sealed class GetQuizDiagnosticsValidator : AbstractValidator<GetQuizDiagnosticsQuery>
{
	public GetQuizDiagnosticsValidator()
	{
		When(x => x.Days.HasValue, () =>
		{
			RuleFor(x => x.Days!.Value)
				.InclusiveBetween(1, 365)
				.WithMessage("Days must be between 1 and 365.");
		});

		When(x => !string.IsNullOrWhiteSpace(x.QuestionTypeCode), () =>
		{
			RuleFor(x => x.QuestionTypeCode!)
				.MaximumLength(50)
				.WithMessage("QuestionTypeCode cannot exceed 50 characters.");
		});

		When(x => x.Limit.HasValue, () =>
		{
			RuleFor(x => x.Limit!.Value)
				.Must(l => l is 5 or 10 or 20)
				.WithMessage("Limit must be 5, 10, or 20.");
		});
	}
}
