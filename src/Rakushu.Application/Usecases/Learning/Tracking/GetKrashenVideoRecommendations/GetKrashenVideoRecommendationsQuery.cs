using MediatR;
using Rakushu.Domain.Common.Results;

namespace Rakushu.Application.Usecases.Learning.Tracking.GetKrashenVideoRecommendations;

public sealed record GetKrashenVideoRecommendationsQuery(
	string Mode = VideoRecommendationConstants.ModeAbility,
	Guid? ExcludeVideoId = null,
	IReadOnlyList<Guid>? ExcludeVideoIds = null,
	int Limit = 6,
	Guid? ExcludeSeriesId = null) : IRequest<Result<VideoRecommendationsResponseDto>>;
