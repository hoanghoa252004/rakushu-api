using MediatR;
using Microsoft.AspNetCore.Mvc;
using Rakushu.Api.Common;
using Rakushu.Api.Extensions;
using Rakushu.Application.Usecases.Analytics.Admin.GetAdminDashboard;
using Rakushu.Domain.Entities.Identity.Role;

namespace Rakushu.Api.Endpoints.Analytics.Admin;

internal sealed class GetAdminDashboard : IEndpoint
{
	public void MapEndpoint(IEndpointRouteBuilder app)
	{
		app.MapAdminAnalyticsEndpoints()
			.MapGet("/dashboard", async (
				[FromQuery] string? period,
				[FromQuery] string? timeZone,
				ISender sender,
				CancellationToken cancellationToken) =>
			{
				var result = await sender.Send(
					new GetAdminDashboardQuery(period, timeZone),
					cancellationToken);
				return result.MatchOk();
			})
			.WithName("GetAdminDashboard")
			.WithSummary("Admin")
			.WithDescription("Returns server-aggregated Admin revenue, transaction, learner, plan breakdown, and 8-month trend analytics.")
			.RequireAuthorization(policy => policy.RequireRole(RoleCodes.SystemAdministrator))
			.Produces<AdminDashboardAnalyticsDto>(StatusCodes.Status200OK)
			.ProducesValidationProblem(StatusCodes.Status400BadRequest)
			.ProducesProblem(StatusCodes.Status401Unauthorized)
			.ProducesProblem(StatusCodes.Status403Forbidden);
	}
}
