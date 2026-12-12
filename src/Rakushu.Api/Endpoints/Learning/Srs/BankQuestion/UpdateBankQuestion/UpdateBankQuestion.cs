using System.Text.Json;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Rakushu.Api.Common;
using Rakushu.Api.Extensions;
using Rakushu.Application.Usecases.Learning.Srs.BankQuestion;
using Rakushu.Application.Usecases.Learning.Srs.BankQuestion.UpdateBankQuestion;
using Rakushu.Domain.Entities.Identity.Role;
using Rakushu.Domain.Entities.Srs.BankQuestion;

namespace Rakushu.Api.Endpoints.Learning.Srs.BankQuestion.UpdateBankQuestion;

internal sealed class UpdateBankQuestion : IEndpoint
{
	public void MapEndpoint(IEndpointRouteBuilder app)
	{
		app.MapSrsQuestionEndpoints()
			// 1. Endpoint
			.MapPut("/{id:guid}", async (
				[FromRoute] Guid id,
				[FromBody] UpdateBankQuestionRequest request,
				ISender sender,
				CancellationToken cancellationToken) =>
			{
				string? rawMediaMetadata = request.MediaMetadata switch
				{
					{ ValueKind: JsonValueKind.String } el => el.GetString(),
					{ ValueKind: JsonValueKind.Object } el => el.GetRawText(),
					_ => null
				};

				Guid? segmentId = request.SegmentId is { } explicitSegId && explicitSegId != Guid.Empty
					? explicitSegId
					: QuestionMediaHelper.ExtractSegmentId(rawMediaMetadata);

				var command = new UpdateBankQuestionCommand(
					id,
					request.Question,
					request.Answers,
					request.CorrectAnswer,
					request.Explanation,
					segmentId);

				var result = await sender.Send(command, cancellationToken);
				return result.MatchNoContent();
			})
			// 2. Description
			.WithName("UpdateBankQuestion")
			.WithSummary("Curator")
			.WithDescription("Updates the question content, answer options, correct answer, explanation, or media segment of a bank question.")
			// 3. Authentication & Authorization
			.RequireAuthorization(policy => policy.RequireRole(RoleCodes.LinguisticCurator))
			// 4. Response
			.Produces(StatusCodes.Status204NoContent)
			.ProducesValidationProblem(StatusCodes.Status400BadRequest)
			.ProducesProblem(StatusCodes.Status401Unauthorized)
			.ProducesProblem(StatusCodes.Status403Forbidden)
			.ProducesProblem(StatusCodes.Status404NotFound)
			.ProducesProblem(StatusCodes.Status500InternalServerError);
	}
}

public sealed record UpdateBankQuestionRequest(
	string Question,
	IReadOnlyList<QuestionAnswerDto>? Answers,
	string CorrectAnswer,
	string? Explanation = null,
	Guid? SegmentId = null,
	JsonElement? MediaMetadata = null);
