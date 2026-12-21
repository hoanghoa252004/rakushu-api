using FluentValidation;

namespace Rakushu.Application.Usecases.Learning.Tracking.GetKrashenVideoRecommendations;

public sealed class GetKrashenVideoRecommendationsValidator
	: AbstractValidator<GetKrashenVideoRecommendationsQuery>
{
	public GetKrashenVideoRecommendationsValidator()
	{
		RuleFor(x => x.Mode)
			.Must(m => string.Equals(m, VideoRecommendationConstants.ModeAbility, StringComparison.OrdinalIgnoreCase)
				|| string.Equals(m, VideoRecommendationConstants.ModeInterest, StringComparison.OrdinalIgnoreCase))
			.WithMessage("Mode must be either 'interest' or 'ability'.");

		RuleFor(x => x.Limit)
			.InclusiveBetween(1, 20);

		RuleFor(x => x.ExcludeVideoId)
			.Must(id => id != Guid.Empty)
			.WithMessage("ExcludeVideoId must not be an empty GUID.")
			.When(x => x.ExcludeVideoId.HasValue);

		RuleForEach(x => x.ExcludeVideoIds)
			.NotEmpty()
			.When(x => x.ExcludeVideoIds is not null);

		RuleFor(x => x.ExcludeSeriesId)
			.Must(id => id != Guid.Empty)
			.WithMessage("ExcludeSeriesId must not be an empty GUID.")
			.When(x => x.ExcludeSeriesId.HasValue);
	}
}
