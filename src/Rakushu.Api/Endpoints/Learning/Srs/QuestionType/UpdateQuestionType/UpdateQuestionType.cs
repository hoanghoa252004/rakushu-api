using MediatR;
using Microsoft.AspNetCore.Mvc;
using Rakushu.Api.Common;
using Rakushu.Api.Extensions;
using Rakushu.Application.Usecases.Learning.Srs.QuestionType.UpdateQuestionType;
using Rakushu.Domain.Entities.Identity.Role;
using Rakushu.Domain.Entities.Srs.QuestionType;

namespace Rakushu.Api.Endpoints.Learning.Srs.QuestionType.UpdateQuestionType;

internal sealed class UpdateQuestionType : IEndpoint
{
	public void MapEndpoint(IEndpointRouteBuilder app)
	{
		app.MapSrsQuestionTypeEndpoints()
			// 1. Endpoint
			.MapPut("/{id:guid}", async (
				[FromRoute] Guid id,
				[FromBody] UpdateQuestionTypeRequest request,
				ISender sender,
				CancellationToken cancellationToken) =>
			{
				var command = new UpdateQuestionTypeCommand(
					id,
					request.Name,
					request.Description,
					request.ExpectedDurationSeconds,
					request.IsActive,
					request.AnswerMode,
					request.SrsStage);

				var result = await sender.Send(command, cancellationToken);
				return result.MatchNoContent();
			})
			// 2. Description
			.WithName("UpdateQuestionType")
			.WithSummary("Curator, Administrator")
			.WithDescription("Updates an SRS question type's name, description, expected duration, active state, SRS stage, and answer mode (when unused). Code is immutable after creation.")
			// 3. Authentication & Authorization
			.RequireAuthorization(policy => policy.RequireRole(RoleCodes.LinguisticCurator, RoleCodes.SystemAdministrator))
			// 4. Response
			.Produces(StatusCodes.Status204NoContent)
			.ProducesValidationProblem(StatusCodes.Status400BadRequest)
			.ProducesProblem(StatusCodes.Status401Unauthorized)
			.ProducesProblem(StatusCodes.Status403Forbidden)
			.ProducesProblem(StatusCodes.Status404NotFound)
			.ProducesProblem(StatusCodes.Status409Conflict)
			.ProducesProblem(StatusCodes.Status500InternalServerError);
	}
}

public sealed record UpdateQuestionTypeRequest(
	string Name,
	string? Description = null,
	int ExpectedDurationSeconds = 15,
	bool IsActive = true,
	QuestionAnswerMode? AnswerMode = null,
	QuestionSrsStage? SrsStage = null);
