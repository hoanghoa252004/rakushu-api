using MediatR;
using Microsoft.AspNetCore.Mvc;
using Rakushu.Api.Common;
using Rakushu.Api.Extensions;
using Rakushu.Application.Usecases.Learning.Tracking;
using Rakushu.Application.Usecases.Learning.Tracking.GetKrashenVideoRecommendations;
using Rakushu.Domain.Entities.Identity.Role;

namespace Rakushu.Api.Endpoints.Learning.Tracking.GetKrashenVideoRecommendations;

internal sealed class GetKrashenVideoRecommendations : IEndpoint
{
	public void MapEndpoint(IEndpointRouteBuilder app)
	{
		app.MapLearningTrackingAnalyticsEndpoints()
			.MapGet("/video-recommendations", async (
				[FromQuery] string? mode,
				[FromQuery] Guid? excludeVideoId,
				[FromQuery] Guid[]? excludeVideoIds,
				[FromQuery] int? limit,
				[FromQuery] Guid? excludeSeriesId,
				ISender sender,
				CancellationToken cancellationToken) =>
			{
				var query = new GetKrashenVideoRecommendationsQuery(
					string.IsNullOrWhiteSpace(mode) ? VideoRecommendationConstants.ModeAbility : mode.Trim(),
					excludeVideoId,
					excludeVideoIds,
					limit ?? 6,
					excludeSeriesId);

				var result = await sender.Send(query, cancellationToken);
				return result.MatchOk();
			})
			.WithName("GetKrashenVideoRecommendations")
			.WithSummary("Learner")
			.WithDescription("Recommends next immersion videos by user interest (mode=interest) or Stephen Krashen's i+1 Comprehensible Input ability formula (mode=ability).")
			.RequireAuthorization(policy => policy.RequireRole(RoleCodes.Learner))
			.Produces<VideoRecommendationsResponseDto>(StatusCodes.Status200OK)
			.ProducesValidationProblem(StatusCodes.Status400BadRequest)
			.ProducesProblem(StatusCodes.Status401Unauthorized)
			.ProducesProblem(StatusCodes.Status403Forbidden)
			.ProducesProblem(StatusCodes.Status500InternalServerError);
	}
}
