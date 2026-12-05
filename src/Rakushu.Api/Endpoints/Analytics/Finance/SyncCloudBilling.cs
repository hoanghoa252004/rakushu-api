using MediatR;
using Rakushu.Api.Common;
using Rakushu.Api.Extensions;
using Rakushu.Application.Usecases.Analytics.Finance.SyncCloudBilling;
using Rakushu.Domain.Entities.Identity.Role;

namespace Rakushu.Api.Endpoints.Analytics.Finance;

internal sealed class SyncCloudBilling : IEndpoint
{
	public void MapEndpoint(IEndpointRouteBuilder app)
	{
		app.MapFinanceAnalyticsEndpoints()
			.MapPost("/billing/sync", async (
				ISender sender,
				CancellationToken cancellationToken) =>
			{
				var result = await sender.Send(new SyncCloudBillingCommand(), cancellationToken);
				return result.MatchOk();
			})
			.WithName("SyncCloudBilling")
			.WithSummary("Administrator")
			.WithDescription("Fetches AWS Cost Explorer / Azure Cost Management billing data and stores it for the finance analytics APIs. Can be run only once per day (Asia/Ho_Chi_Minh); returns 400 if billing was already synced today. Returns the number of synced periods.")
			.RequireAuthorization(policy => policy.RequireRole(RoleCodes.SystemAdministrator))
			.Produces<int>(StatusCodes.Status200OK)
			.ProducesProblem(StatusCodes.Status400BadRequest)
			.ProducesProblem(StatusCodes.Status401Unauthorized)
			.ProducesProblem(StatusCodes.Status403Forbidden)
			.ProducesProblem(StatusCodes.Status500InternalServerError);
	}
}
