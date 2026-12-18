using MediatR;
using Rakushu.Application.Abstractions.Infrastructure.Authentication;
using Rakushu.Application.Abstractions.Infrastructure.Storage;
using Rakushu.Application.Common.Pagination;
using Rakushu.Application.Usecases.Material.Video;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Identity.User;
using Rakushu.Domain.Entities.Knowledge.ContentCategory;
using Rakushu.Domain.Entities.Material.Series;
using Rakushu.Domain.Entities.Material.Video;

namespace Rakushu.Application.Usecases.Material.Video.GetMyVideos;

internal sealed class GetMyVideosHandler : IRequestHandler<GetMyVideosQuery, Result<PaginatedList<VideoDetailDto>>>
{
	private readonly IVideoRepository _repository;
	private readonly ICurrentUserContext _currentUserContext;

	private readonly IStorageService _storageService;

	public GetMyVideosHandler(
		IVideoRepository repository,
		ICurrentUserContext currentUserContext,
		IStorageService storageService)
	{
		_repository = repository;
		_currentUserContext = currentUserContext;
		_storageService = storageService;
	}

	public async Task<Result<PaginatedList<VideoDetailDto>>> Handle(GetMyVideosQuery request, CancellationToken cancellationToken)
	{
		if (_currentUserContext.UserId is null)
			return Result.Failure<PaginatedList<VideoDetailDto>>(VideoErrors.NotFound);

		var userId = UserId.From(_currentUserContext.UserId.Value);
		IReadOnlyCollection<VideoSource> sourceTypes = new[] { VideoSource.UploadedByLearner, VideoSource.ImportedFromExternal };
		if (!string.IsNullOrWhiteSpace(request.SourceType))
		{
			if (!Enum.TryParse<VideoSource>(request.SourceType, true, out var parsedSource) || !sourceTypes.Contains(parsedSource))
				return Result.Failure<PaginatedList<VideoDetailDto>>(VideoErrors.InvalidVideoSource);
			sourceTypes = new[] { parsedSource };
		}

		var (videos, totalCount) = await _repository.GetPagedAsync(
			sourceTypes,
			null,
			_currentUserContext.UserId.Value,
			request.SearchKey,
			request.ContentCategoryId,
			request.SeriesId,
			request.PageNumber,
			request.PageSize,
			cancellationToken,
			request.SortAscending);

		var items = videos.Select(VideoDetailDto.FromEntity).ToList();

		// Generate pre-signed URLs for media assets
		var enrichedItems = await Task.WhenAll(
			items.Select(async video =>
			{
				var mediaAssets = await Task.WhenAll(
					video.MediaAssets.Select(async mediaAsset =>
					{
						var signedUrl = await _storageService
							.CreatePresignedReadUrlAsync(
								mediaAsset.StorageKey,
								cancellationToken);

						return mediaAsset with
						{
							StorageKey = signedUrl
						};
					}));

				if (video.Series?.ThumbnailKey != null)
				{
					var thumbnailUrl = await _storageService.CreatePresignedReadUrlAsync(video.Series.ThumbnailKey, cancellationToken);

					video = video with { Series = video.Series with { ThumbnailKey = thumbnailUrl } };
				}

				return video with
				{
					MediaAssets = mediaAssets
				};
			}));

		// Create paginated result
		var pagedResult = PaginatedList<VideoDetailDto>.Create(
			enrichedItems,
			totalCount,
			request.PageNumber,
			request.PageSize);
		
		return Result.Success(pagedResult);
	}
}
