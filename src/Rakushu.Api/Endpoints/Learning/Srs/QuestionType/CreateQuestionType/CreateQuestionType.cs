using MediatR;
using Microsoft.AspNetCore.Mvc;
using Rakushu.Api.Common;
using Rakushu.Api.Extensions;
using Rakushu.Application.Usecases.Learning.Srs.QuestionType.CreateQuestionType;
using Rakushu.Domain.Entities.Identity.Role;
using Rakushu.Domain.Entities.Srs.QuestionType;

namespace Rakushu.Api.Endpoints.Learning.Srs.QuestionType.CreateQuestionType;

internal sealed class CreateQuestionType : IEndpoint
{
	public void MapEndpoint(IEndpointRouteBuilder app)
	{
		app.MapSrsQuestionTypeEndpoints()
			// 1. Endpoint
			.MapPost("", async (
				[FromBody] CreateQuestionTypeRequest request,
				ISender sender,
				CancellationToken cancellationToken) =>
			{
				var command = new CreateQuestionTypeCommand(
					request.Code,
					request.Name,
					request.Description,
					request.ExpectedDurationSeconds,
					request.IsActive,
					request.AnswerMode,
					request.SrsStage);

				var result = await sender.Send(command, cancellationToken);
				return result.MatchCreated("GetQuestionTypeById", id => new { id });
			})
			// 2. Description
			.WithName("CreateQuestionType")
			.WithSummary("Curator, Administrator")
			.WithDescription("Creates a new SRS question type.")
			// 3. Authentication & Authorization
			.RequireAuthorization(policy => policy.RequireRole(RoleCodes.LinguisticCurator, RoleCodes.SystemAdministrator))
			// 4. Response
			.Produces<Guid>(StatusCodes.Status201Created)
			.ProducesValidationProblem(StatusCodes.Status400BadRequest)
			.ProducesProblem(StatusCodes.Status401Unauthorized)
			.ProducesProblem(StatusCodes.Status403Forbidden)
			.ProducesProblem(StatusCodes.Status409Conflict)
			.ProducesProblem(StatusCodes.Status500InternalServerError);
	}
}

public sealed record CreateQuestionTypeRequest(
	string Code,
	string Name,
	string? Description = null,
	int ExpectedDurationSeconds = 15,
	bool IsActive = true,
	QuestionAnswerMode AnswerMode = QuestionAnswerMode.MultipleChoice,
	QuestionSrsStage SrsStage = QuestionSrsStage.Recognition);
