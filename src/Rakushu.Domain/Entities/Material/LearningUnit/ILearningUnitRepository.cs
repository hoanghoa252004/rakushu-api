using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Entities.Knowledge.KnowledgeUnit;
using Rakushu.Domain.Entities.Material.Video;

namespace Rakushu.Domain.Entities.Material.LearningUnit;

public interface ILearningUnitRepository : IBaseRepository<LearningUnit, LearningUnitId>
{
	Task<LearningUnit?> GetDetailByIdAsync(LearningUnitId id, CancellationToken cancellationToken = default);

	Task<(IReadOnlyList<LearningUnit> Items, int TotalCount)> GetPagedByVideoIdAsync(
		VideoId videoId,
		KnowledgeUnitType? knowledgeType,
		int pageNumber,
		int pageSize,
		CancellationToken cancellationToken = default);

	Task<IReadOnlyDictionary<Guid, LearningUnitMediaContext>> GetMediaContextByMeaningIdsAsync(
		IReadOnlyCollection<Guid> meaningIds,
		CancellationToken cancellationToken = default);

	Task<IReadOnlyDictionary<Guid, IReadOnlyList<LearningUnitMediaContext>>> GetMediaContextsByMeaningIdsAsync(
		IReadOnlyCollection<Guid> meaningIds,
		int maxVideosPerMeaning = 5,
		CancellationToken cancellationToken = default);

	Task<IReadOnlyList<LearningUnitMediaContext>> GetMediaContextsByMeaningIdAsync(
		Knowledge.KnowledgeMeaning.KnowledgeMeaningId meaningId,
		int maxCount = 10,
		bool curatedReadyOnly = false,
		CancellationToken cancellationToken = default);

	Task<IReadOnlyDictionary<Guid, IReadOnlyList<LearningUnitMediaContext>>> GetMediaContextsByMeaningIdsAndVideoIdsAsync(
		IReadOnlyCollection<Guid> meaningIds,
		IReadOnlyCollection<Guid> videoIds,
		CancellationToken cancellationToken = default);

	Task<IReadOnlyDictionary<Guid, IReadOnlyList<LearningUnitMediaContext>>> GetMediaContextsByMeaningIdsAndSegmentIdsAsync(
		IReadOnlyCollection<Guid> meaningIds,
		IReadOnlyCollection<Guid> segmentIds,
		CancellationToken cancellationToken = default);

	Task<IReadOnlyDictionary<Guid, LearningUnitMediaContext>> GetMediaContextBySegmentIdsAsync(
		IReadOnlyCollection<Guid> segmentIds,
		CancellationToken cancellationToken = default);

	Task<(LearningUnit? Unit, IReadOnlyList<LearningUnit> SegmentUnits)> GetCurationContextByIdAsync(
		LearningUnitId id,
		CancellationToken cancellationToken = default);

	Task<bool> HasAnyWithMeaningIdsAsync(
		IReadOnlyCollection<Knowledge.KnowledgeMeaning.KnowledgeMeaningId> meaningIds,
		CancellationToken cancellationToken = default);
}
