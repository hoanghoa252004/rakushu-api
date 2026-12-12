using Rakushu.Domain.Entities.Identity.User;
using Rakushu.Domain.Entities.Learning.LearnerVideoProgress;
using Rakushu.Domain.Entities.Material.Transcript;
using Rakushu.Domain.Entities.Material.Video;

namespace Rakushu.Application.Usecases.Learning.Srs;

internal sealed class LearnerListeningFilter : ILearnerListeningFilter
{
	private readonly ILearnerVideoProgressRepository _progressRepository;

	public LearnerListeningFilter(ILearnerVideoProgressRepository progressRepository)
	{
		_progressRepository = progressRepository;
	}

	public async Task<HashSet<Guid>> GetListenedSegmentIdsAsync(
		UserId userId,
		IReadOnlyCollection<TranscriptSegmentTimingInfo> segments,
		CancellationToken cancellationToken = default)
	{
		var listened = new HashSet<Guid>();
		if (segments is null || segments.Count == 0)
		{
			return listened;
		}

		var videoIds = segments
			.Select(s => s.VideoId)
			.Where(id => id != Guid.Empty)
			.Distinct()
			.Select(VideoId.From)
			.ToList();

		if (videoIds.Count == 0)
		{
			return listened;
		}

		var watchedByVideo = await _progressRepository.GetWatchedIntervalsByUserAndVideosAsync(
			userId,
			videoIds,
			cancellationToken);

		if (watchedByVideo.Count == 0)
		{
			return listened;
		}

		foreach (var seg in segments)
		{
			if (HasListenedSegment(watchedByVideo, seg.VideoId, seg.StartTime, seg.EndTime))
			{
				listened.Add(seg.SegmentId);
			}
		}

		return listened;
	}

	public bool HasListenedSegment(
		IReadOnlyDictionary<Guid, IReadOnlyList<double[]>> watchedByVideo,
		Guid videoId,
		TimeSpan startTime,
		TimeSpan endTime)
	{
		if (videoId == Guid.Empty || !watchedByVideo.TryGetValue(videoId, out var intervals) || intervals.Count == 0)
		{
			return false;
		}

		var segStart = Math.Max(0, startTime.TotalSeconds);
		var segEnd = Math.Max(segStart, endTime.TotalSeconds);

		foreach (var iv in intervals)
		{
			if (iv is null || iv.Length < 2 || iv[1] <= iv[0])
			{
				continue;
			}

			if (segStart <= iv[1] && segEnd >= iv[0])
			{
				return true;
			}
		}

		return false;
	}
}
