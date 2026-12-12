using Microsoft.EntityFrameworkCore;
using Rakushu.Domain.Entities.Knowledge.KnowledgeMeaning;
using Rakushu.Domain.Entities.Knowledge.KnowledgeUnit;
using Rakushu.Domain.Entities.Material.LearningUnit;
using Rakushu.Domain.Entities.Material.Transcript.TranscriptSegment;
using Rakushu.Domain.Entities.Material.Video;

namespace Rakushu.Persistence.Repositories;

public sealed class LearningUnitRepository : BaseRepository<LearningUnit, LearningUnitId>, ILearningUnitRepository
{
	public LearningUnitRepository(RakushuDbContext context) : base(context) { }

	public async Task<LearningUnit?> GetDetailByIdAsync(LearningUnitId id, CancellationToken cancellationToken = default)
	{
		return await _context.LearningUnits
			//.AsNoTracking()
			.Include(l => l.KnowledgeMeaning)
				.ThenInclude(m => m.KnowledgeUnit)
					.ThenInclude(u => u.KnowledgeCollection)

			.Include(l => l.KnowledgeMeaning)
				.ThenInclude(m => m.KnowledgeUnit)
					.ThenInclude(u => u.ProficiencyLevel)

			.Include(l => l.KnowledgeMeaning)
				.ThenInclude(m => m.KnowledgeUnit)
					.ThenInclude(u => u.Meanings)

			.AsSplitQuery()
			.FirstOrDefaultAsync(l => l.Id == id, cancellationToken);
	}

	public async Task<(IReadOnlyList<LearningUnit> Items, int TotalCount)> GetPagedByVideoIdAsync(
		VideoId videoId,
		KnowledgeUnitType? knowledgeType,
		int pageNumber,
		int pageSize,
		CancellationToken cancellationToken = default)
	{
		var query = _context.LearningUnits
			//.AsNoTracking()
			.Where(l => l.TranscriptSegment.Transcript.VideoId == videoId
				&& l.KnowledgeMeaning.IsActive);

		if (knowledgeType.HasValue)
			query = query.Where(l => l.KnowledgeMeaning.KnowledgeUnit.KnowledgeType == knowledgeType.Value);

		var total = await query.CountAsync(cancellationToken);

		var items = await query
			.Include(l => l.KnowledgeMeaning)
				.ThenInclude(m => m.KnowledgeUnit)
					.ThenInclude(u => u.KnowledgeCollection)
			.Include(l => l.KnowledgeMeaning)
				.ThenInclude(m => m.KnowledgeUnit)
					.ThenInclude(u => u.ProficiencyLevel)
			.OrderBy(l => l.TranscriptSegment.Sequence)
			.ThenBy(l => l.StartTokenIndex)
			.Skip((pageNumber - 1) * pageSize)
			.Take(pageSize)
			.ToListAsync(cancellationToken);

		return (items, total);
	}

	public async Task<IReadOnlyDictionary<Guid, LearningUnitMediaContext>> GetMediaContextByMeaningIdsAsync(
		IReadOnlyCollection<Guid> meaningIds,
		CancellationToken cancellationToken = default)
	{
		if (meaningIds == null || meaningIds.Count == 0)
			return new Dictionary<Guid, LearningUnitMediaContext>();

		var typedMeaningIds = meaningIds.Select(KnowledgeMeaningId.From).ToList();

		var learningUnits = await _context.LearningUnits
			.AsNoTracking()
			.Where(lu => typedMeaningIds.Contains(lu.KnowledgeMeaningId))
			.Include(lu => lu.TranscriptSegment)
				.ThenInclude(ts => ts.Transcript)
					.ThenInclude(t => t.Video)
						.ThenInclude(v => v.MediaAssets)
			.Include(lu => lu.TranscriptSegment)
				.ThenInclude(ts => ts.Subtitle)
			.ToListAsync(cancellationToken);

		var result = new Dictionary<Guid, LearningUnitMediaContext>();

		foreach (var lu in learningUnits)
		{
			var meaningGuid = lu.KnowledgeMeaningId.Value;
			if (result.ContainsKey(meaningGuid))
				continue;

			var segment = lu.TranscriptSegment;
			var video = segment?.Transcript?.Video;
			if (video is null || segment is null)
				continue;

			var videoAsset = video.MediaAssets
				.FirstOrDefault(a => a.AssetType == Rakushu.Domain.Entities.Material.Video.MediaAsset.MediaAssetType.Video);

			result[meaningGuid] = new LearningUnitMediaContext(
				meaningGuid,
				video.Id.Value,
				video.Title,
				videoAsset?.StorageKey,
				video.SourceUrl,
				segment.StartTime,
				segment.EndTime,
				segment.Text,
				segment.Subtitle?.Text,
				lu.StartTokenIndex,
				lu.EndTokenIndex,
				segment.Id.Value,
				lu.Id.Value);
		}

		return result;
	}

	public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<LearningUnitMediaContext>>> GetMediaContextsByMeaningIdsAsync(
		IReadOnlyCollection<Guid> meaningIds,
		int maxVideosPerMeaning = 5,
		CancellationToken cancellationToken = default)
	{
		if (meaningIds == null || meaningIds.Count == 0)
			return new Dictionary<Guid, IReadOnlyList<LearningUnitMediaContext>>();

		var typedMeaningIds = meaningIds.Select(KnowledgeMeaningId.From).ToList();

		var learningUnits = await _context.LearningUnits
			.AsNoTracking()
			.Where(lu => typedMeaningIds.Contains(lu.KnowledgeMeaningId))
			.Include(lu => lu.TranscriptSegment)
				.ThenInclude(ts => ts.Transcript)
					.ThenInclude(t => t.Video)
						.ThenInclude(v => v.MediaAssets)
			.Include(lu => lu.TranscriptSegment)
				.ThenInclude(ts => ts.Subtitle)
			.ToListAsync(cancellationToken);

		var result = new Dictionary<Guid, IReadOnlyList<LearningUnitMediaContext>>();

		foreach (var group in learningUnits.GroupBy(lu => lu.KnowledgeMeaningId.Value))
		{
			var list = new List<LearningUnitMediaContext>();
			var seenVideos = new HashSet<Guid>();

			foreach (var lu in group)
			{
				var segment = lu.TranscriptSegment;
				var video = segment?.Transcript?.Video;
				if (video is null || segment is null)
					continue;

				// Distinct by VideoId to show different videos containing this word
				if (!seenVideos.Add(video.Id.Value))
					continue;

				var videoAsset = video.MediaAssets
					.FirstOrDefault(a => a.AssetType == Rakushu.Domain.Entities.Material.Video.MediaAsset.MediaAssetType.Video);

				list.Add(new LearningUnitMediaContext(
					group.Key,
					video.Id.Value,
					video.Title,
					videoAsset?.StorageKey,
					video.SourceUrl,
					segment.StartTime,
					segment.EndTime,
					segment.Text,
					segment.Subtitle?.Text,
					lu.StartTokenIndex,
					lu.EndTokenIndex,
					segment.Id.Value,
					lu.Id.Value));

				if (list.Count >= maxVideosPerMeaning)
					break;
			}

			result[group.Key] = list;
		}

		return result;
	}

	public async Task<IReadOnlyList<LearningUnitMediaContext>> GetMediaContextsByMeaningIdAsync(
		KnowledgeMeaningId meaningId,
		int maxCount = 10,
		bool curatedReadyOnly = false,
		CancellationToken cancellationToken = default)
	{
		var query = _context.LearningUnits
			.AsNoTracking()
			.Where(lu => lu.KnowledgeMeaningId == meaningId);

		if (curatedReadyOnly)
		{
			query = query.Where(lu =>
				lu.TranscriptSegment.Transcript.Video.SourceType == VideoSource.Curated
				&& lu.TranscriptSegment.Transcript.Video.Status == VideoStatus.Ready);
		}

		var learningUnits = await query
			.Include(lu => lu.TranscriptSegment)
				.ThenInclude(ts => ts.Transcript)
					.ThenInclude(t => t.Video)
						.ThenInclude(v => v.MediaAssets)
			.Include(lu => lu.TranscriptSegment)
				.ThenInclude(ts => ts.Subtitle)
			.OrderBy(lu => lu.TranscriptSegment.Transcript.Video.SortOrder)
			.ThenBy(lu => lu.TranscriptSegment.Transcript.Video.Title)
			.ThenBy(lu => lu.TranscriptSegment.StartTime)
			.Take(maxCount)
			.ToListAsync(cancellationToken);

		var list = new List<LearningUnitMediaContext>(learningUnits.Count);

		foreach (var lu in learningUnits)
		{
			var segment = lu.TranscriptSegment;
			var video = segment?.Transcript?.Video;
			if (video is null || segment is null)
				continue;

			var videoAsset = video.MediaAssets
				.FirstOrDefault(a => a.AssetType == Rakushu.Domain.Entities.Material.Video.MediaAsset.MediaAssetType.Video);

			list.Add(new LearningUnitMediaContext(
				meaningId.Value,
				video.Id.Value,
				video.Title,
				videoAsset?.StorageKey,
				video.SourceUrl,
				segment.StartTime,
				segment.EndTime,
				segment.Text,
				segment.Subtitle?.Text,
				lu.StartTokenIndex,
				lu.EndTokenIndex,
				segment.Id.Value,
				lu.Id.Value,
				lu.DetectionMethod));
		}

		return list;
	}

	public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<LearningUnitMediaContext>>> GetMediaContextsByMeaningIdsAndVideoIdsAsync(
		IReadOnlyCollection<Guid> meaningIds,
		IReadOnlyCollection<Guid> videoIds,
		CancellationToken cancellationToken = default)
	{
		if (meaningIds is null || meaningIds.Count == 0 || videoIds is null || videoIds.Count == 0)
		{
			return new Dictionary<Guid, IReadOnlyList<LearningUnitMediaContext>>();
		}

		var typedMeaningIds = meaningIds.Where(id => id != Guid.Empty).Distinct().Select(KnowledgeMeaningId.From).ToList();
		var typedVideoIds = videoIds.Where(id => id != Guid.Empty).Distinct().Select(VideoId.From).ToList();
		if (typedMeaningIds.Count == 0 || typedVideoIds.Count == 0)
		{
			return new Dictionary<Guid, IReadOnlyList<LearningUnitMediaContext>>();
		}

		var learningUnits = await QueryMediaContextLearningUnits(
			lu => typedMeaningIds.Contains(lu.KnowledgeMeaningId)
				&& typedVideoIds.Contains(lu.TranscriptSegment.Transcript.VideoId),
			cancellationToken);

		return MapGroupedMediaContexts(learningUnits);
	}

	public async Task<IReadOnlyDictionary<Guid, IReadOnlyList<LearningUnitMediaContext>>> GetMediaContextsByMeaningIdsAndSegmentIdsAsync(
		IReadOnlyCollection<Guid> meaningIds,
		IReadOnlyCollection<Guid> segmentIds,
		CancellationToken cancellationToken = default)
	{
		if (meaningIds is null || meaningIds.Count == 0 || segmentIds is null || segmentIds.Count == 0)
		{
			return new Dictionary<Guid, IReadOnlyList<LearningUnitMediaContext>>();
		}

		var typedMeaningIds = meaningIds.Where(id => id != Guid.Empty).Distinct().Select(KnowledgeMeaningId.From).ToList();
		var typedSegmentIds = segmentIds.Where(id => id != Guid.Empty).Distinct().Select(TranscriptSegmentId.From).ToList();
		if (typedMeaningIds.Count == 0 || typedSegmentIds.Count == 0)
		{
			return new Dictionary<Guid, IReadOnlyList<LearningUnitMediaContext>>();
		}

		var learningUnits = await QueryMediaContextLearningUnits(
			lu => typedMeaningIds.Contains(lu.KnowledgeMeaningId)
				&& typedSegmentIds.Contains(lu.TranscriptSegmentId),
			cancellationToken);

		return MapGroupedMediaContexts(learningUnits);
	}

	private async Task<List<LearningUnit>> QueryMediaContextLearningUnits(
		System.Linq.Expressions.Expression<Func<LearningUnit, bool>> predicate,
		CancellationToken cancellationToken)
	{
		return await _context.LearningUnits
			.AsNoTracking()
			.Where(predicate)
			.Include(lu => lu.TranscriptSegment)
				.ThenInclude(ts => ts.Transcript)
					.ThenInclude(t => t.Video)
						.ThenInclude(v => v.MediaAssets)
			.Include(lu => lu.TranscriptSegment)
				.ThenInclude(ts => ts.Subtitle)
			.OrderBy(lu => lu.TranscriptSegment.Transcript.Video.SortOrder)
			.ThenBy(lu => lu.TranscriptSegment.Transcript.Video.Title)
			.ThenBy(lu => lu.TranscriptSegment.StartTime)
			.AsSplitQuery()
			.ToListAsync(cancellationToken);
	}

	private static Dictionary<Guid, IReadOnlyList<LearningUnitMediaContext>> MapGroupedMediaContexts(
		IEnumerable<LearningUnit> learningUnits)
	{
		var result = new Dictionary<Guid, IReadOnlyList<LearningUnitMediaContext>>();
		foreach (var group in learningUnits.GroupBy(lu => lu.KnowledgeMeaningId.Value))
		{
			var list = new List<LearningUnitMediaContext>();
			foreach (var lu in group)
			{
				var segment = lu.TranscriptSegment;
				var video = segment?.Transcript?.Video;
				if (video is null || segment is null)
				{
					continue;
				}

				var videoAsset = video.MediaAssets
					.FirstOrDefault(a => a.AssetType == Rakushu.Domain.Entities.Material.Video.MediaAsset.MediaAssetType.Video);

				list.Add(new LearningUnitMediaContext(
					group.Key,
					video.Id.Value,
					video.Title,
					videoAsset?.StorageKey,
					video.SourceUrl,
					segment.StartTime,
					segment.EndTime,
					segment.Text,
					segment.Subtitle?.Text,
					lu.StartTokenIndex,
					lu.EndTokenIndex,
					segment.Id.Value,
					lu.Id.Value,
					lu.DetectionMethod));
			}

			result[group.Key] = list;
		}

		return result;
	}

	public async Task<IReadOnlyDictionary<Guid, LearningUnitMediaContext>> GetMediaContextBySegmentIdsAsync(
		IReadOnlyCollection<Guid> segmentIds,
		CancellationToken cancellationToken = default)
	{
		if (segmentIds == null || segmentIds.Count == 0)
			return new Dictionary<Guid, LearningUnitMediaContext>();

		var typedSegmentIds = segmentIds.Select(TranscriptSegmentId.From).ToList();

		var learningUnits = await _context.LearningUnits
			.AsNoTracking()
			.Where(lu => typedSegmentIds.Contains(lu.TranscriptSegmentId))
			.Include(lu => lu.TranscriptSegment)
				.ThenInclude(ts => ts.Transcript)
					.ThenInclude(t => t.Video)
						.ThenInclude(v => v.MediaAssets)
			.Include(lu => lu.TranscriptSegment)
				.ThenInclude(ts => ts.Subtitle)
			.ToListAsync(cancellationToken);

		var result = new Dictionary<Guid, LearningUnitMediaContext>();

		foreach (var lu in learningUnits)
		{
			var segmentGuid = lu.TranscriptSegmentId.Value;
			if (result.ContainsKey(segmentGuid))
				continue;

			var segment = lu.TranscriptSegment;
			var video = segment?.Transcript?.Video;
			if (video is null || segment is null)
				continue;

			var videoAsset = video.MediaAssets
				.FirstOrDefault(a => a.AssetType == Rakushu.Domain.Entities.Material.Video.MediaAsset.MediaAssetType.Video);

			result[segmentGuid] = new LearningUnitMediaContext(
				lu.KnowledgeMeaningId.Value,
				video.Id.Value,
				video.Title,
				videoAsset?.StorageKey,
				video.SourceUrl,
				segment.StartTime,
				segment.EndTime,
				segment.Text,
				segment.Subtitle?.Text,
				lu.StartTokenIndex,
				lu.EndTokenIndex,
				segmentGuid);
		}

		return result;
	}

	public async Task<(LearningUnit? Unit, IReadOnlyList<LearningUnit> SegmentUnits)> GetCurationContextByIdAsync(
		LearningUnitId id,
		CancellationToken cancellationToken = default)
	{
		var unit = await _context.LearningUnits
			.AsNoTracking()
			.Include(lu => lu.KnowledgeMeaning)
				.ThenInclude(km => km.KnowledgeUnit)
			.Include(lu => lu.TranscriptSegment)
				.ThenInclude(ts => ts.Transcript)
					.ThenInclude(t => t.Video)
						.ThenInclude(v => v.MediaAssets)
			.Include(lu => lu.TranscriptSegment)
				.ThenInclude(ts => ts.Subtitle)
			.Include(lu => lu.TranscriptSegment)
				.ThenInclude(ts => ts.Bunsetsus)
					.ThenInclude(b => b.Tokens)
						.ThenInclude(tok => tok.JapanesePartOfSpeech)
			.AsSplitQuery()
			.FirstOrDefaultAsync(lu => lu.Id == id, cancellationToken);

		if (unit is null)
			return (null, Array.Empty<LearningUnit>());

		var segmentUnits = await _context.LearningUnits
			.AsNoTracking()
			.Where(lu => lu.TranscriptSegmentId == unit.TranscriptSegmentId)
			.Include(lu => lu.KnowledgeMeaning)
				.ThenInclude(km => km.KnowledgeUnit)
			.ToListAsync(cancellationToken);

		return (unit, segmentUnits);
	}

	public async Task<bool> HasAnyWithMeaningIdsAsync(
		IReadOnlyCollection<KnowledgeMeaningId> meaningIds,
		CancellationToken cancellationToken = default)
	{
		if (meaningIds is null || meaningIds.Count == 0)
		{
			return false;
		}

		return await _context.LearningUnits
			.AnyAsync(lu => meaningIds.Contains(lu.KnowledgeMeaningId), cancellationToken);
	}
}
