using MediatR;
using Microsoft.AspNetCore.Mvc;
using Rakushu.Api.Common;
using Rakushu.Api.Extensions;
using Rakushu.Application.Usecases.Learning.Srs.QuestionType;
using Rakushu.Application.Usecases.Learning.Srs.QuestionType.GetQuestionTypes;
using Rakushu.Domain.Entities.Identity.Role;

namespace Rakushu.Api.Endpoints.Learning.Srs.QuestionType.GetQuestionTypes;

internal sealed class GetQuestionTypes : IEndpoint
{
	public void MapEndpoint(IEndpointRouteBuilder app)
	{
		app.MapSrsQuestionTypeEndpoints()
			// 1. Endpoint
			.MapGet("", async (
				ISender sender,
				CancellationToken cancellationToken,
				[FromQuery] bool includeInactive = false,
				[FromQuery] string? searchTerm = null) =>
			{
				var query = new GetQuestionTypesQuery(includeInactive, searchTerm);
				var result = await sender.Send(query, cancellationToken);
				return result.MatchOk();
			})
			// 2. Description
			.WithName("GetQuestionTypes")
			.WithSummary("Curator, Administrator")
			.WithDescription("Retrieves SRS question types. Defaults to active question types only unless includeInactive=true is specified.")
			// 3. Authentication & Authorization
			.RequireAuthorization(policy => policy.RequireRole(RoleCodes.LinguisticCurator, RoleCodes.SystemAdministrator))
			// 4. Response
			.Produces<IReadOnlyList<QuestionTypeDto>>(StatusCodes.Status200OK)
			.ProducesProblem(StatusCodes.Status401Unauthorized)
			.ProducesProblem(StatusCodes.Status403Forbidden)
			.ProducesProblem(StatusCodes.Status500InternalServerError);
	}
}
