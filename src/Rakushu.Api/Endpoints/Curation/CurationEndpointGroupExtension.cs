using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace Rakushu.Api.Endpoints.Curation;

internal static class CurationEndpointGroupExtension
{
	internal static RouteGroupBuilder MapLearnerCurationEndpoints(this IEndpointRouteBuilder app)
	{
		return app.MapGroup("/api/reports/issues")
			.WithTags("Report - Learner")
			.WithGroupName("report");
	}

	internal static RouteGroupBuilder MapCuratorCurationEndpoints(this IEndpointRouteBuilder app)
	{
		return app.MapGroup("/api/reports")
			.WithTags("Report - Curator")
			.WithGroupName("report");
	}
}
