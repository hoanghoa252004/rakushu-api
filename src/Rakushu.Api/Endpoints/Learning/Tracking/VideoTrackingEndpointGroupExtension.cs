namespace Rakushu.Api.Endpoints.Learning.Tracking;

internal static class VideoTrackingEndpointGroupExtension
{
	internal static RouteGroupBuilder MapLearningVideoTrackingEndpoints(this IEndpointRouteBuilder app)
	{
		return app.MapGroup("/api/tracking/videos")
			.WithTags("Watch History & Progress")
			.WithGroupName("tracking");
	}

	internal static RouteGroupBuilder MapLearningTrackingAnalyticsEndpoints(this IEndpointRouteBuilder app)
	{
		return app.MapGroup("/api/tracking")
			.WithTags("Immersion Analytics")
			.WithGroupName("tracking");
	}
}
