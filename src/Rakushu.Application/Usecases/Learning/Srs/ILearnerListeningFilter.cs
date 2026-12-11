using Rakushu.Domain.Entities.Identity.User;
using Rakushu.Domain.Entities.Material.Transcript;

namespace Rakushu.Application.Usecases.Learning.Srs;

public interface ILearnerListeningFilter
{
	Task<HashSet<Guid>> GetListenedSegmentIdsAsync(
		UserId userId,
		IReadOnlyCollection<TranscriptSegmentTimingInfo> segments,
		CancellationToken cancellationToken = default);

	bool HasListenedSegment(
		IReadOnlyDictionary<Guid, IReadOnlyList<double[]>> watchedByVideo,
		Guid videoId,
		TimeSpan startTime,
		TimeSpan endTime);
}
