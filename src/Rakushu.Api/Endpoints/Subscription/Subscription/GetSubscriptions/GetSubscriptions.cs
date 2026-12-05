using MediatR;
using Microsoft.AspNetCore.Mvc;
using Rakushu.Api.Common;
using Rakushu.Api.Extensions;
using Rakushu.Application.Common.Pagination;
using Rakushu.Application.Usecases.Subscription.Subscription.GetSubscriptions;
using Rakushu.Domain.Entities.Identity.Role;

namespace Rakushu.Api.Endpoints.Subscription.Subscription.GetSubscriptions;

internal sealed class GetSubscriptions : IEndpoint
{
	public void MapEndpoint(IEndpointRouteBuilder app)
	{
		app.MapSubscriptionEndpoints()
			// 1. Endpoint
			.MapGet("/", async (
				[AsParameters] PaginationRequest pagination,
				[FromQuery] Guid? userId,
				[FromQuery] Guid? planId,
				[FromQuery] string? status,
				[FromQuery] string? fromDate,
				[FromQuery] string? toDate,
				ISender sender,
				CancellationToken cancellationToken
				) =>
			{
				if (!TryParseDate(fromDate, out var from) || !TryParseDate(toDate, out var to))
					return Results.Problem("Date must be in dd/MM/yyyy format.", statusCode: StatusCodes.Status400BadRequest);
				if (from.HasValue && to.HasValue && from > to)
					return Results.Problem("fromDate must be before or equal to toDate.", statusCode: StatusCodes.Status400BadRequest);

				var query = new GetSubscriptionsQuery(
					pagination.PageNumber,
					pagination.PageSize,
					userId,
					planId,
					status,
					from,
					to);

				var result = await sender.Send(query, cancellationToken);

				return result.MatchOk();
			})
			// 2. Description
			.WithName("GetSubscriptions")
			.WithSummary("Admin")
			.WithDescription("Retrieves a paginated list of all subscriptions with optional filtering. fromDate/toDate (dd/MM/yyyy, inclusive) filter by subscription start date.")
			// 3.
			.RequireAuthorization(policy => policy.RequireRole(RoleCodes.SystemAdministrator))
			// 4. Response
			.Produces<PaginatedList<SubscriptionDto>>(StatusCodes.Status200OK)
			.ProducesValidationProblem(StatusCodes.Status400BadRequest)
			.ProducesProblem(StatusCodes.Status401Unauthorized)
			.ProducesProblem(StatusCodes.Status403Forbidden)
			.ProducesProblem(StatusCodes.Status500InternalServerError);
	}

	private static bool TryParseDate(string? value, out DateOnly? date)
	{
		date = null;
		if (string.IsNullOrWhiteSpace(value))
			return true;
		if (!DateOnly.TryParseExact(value, "dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var parsed))
			return false;
		date = parsed;
		return true;
	}
}
