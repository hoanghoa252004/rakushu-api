using Microsoft.EntityFrameworkCore;
using Rakushu.Domain.Entities.Material.Transcript;
using Rakushu.Domain.Entities.Material.Transcript.TranscriptSegment;
using Rakushu.Domain.Entities.Material.Video;
using Rakushu.Domain.Entities.Material.Video.MediaAsset;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using TranscriptSegmentEntity = Rakushu.Domain.Entities.Material.Transcript.TranscriptSegment.TranscriptSegment;

namespace Rakushu.Persistence.Repositories;
public sealed class TranscriptRepository : BaseRepository<Transcript, TranscriptId>, ITranscriptRepository
{
	public TranscriptRepository(RakushuDbContext context) : base(context)
	{
	}

	public async Task<Transcript?> GetByVideoIdAsync(
	VideoId videoId,
	int pageNumber,
	int pageSize,
	CancellationToken cancellationToken = default)
	{
		var skip = (pageNumber - 1) * pageSize;

		return await _context.Transcripts
			.AsNoTracking()
			.AsSplitQuery()

			.Include(t => t.TranscriptSegments
				.OrderBy(s => s.Sequence)
				.Skip(skip)
				.Take(pageSize))
				.ThenInclude(s => s.Subtitle)

			.Include(t => t.TranscriptSegments
				.OrderBy(s => s.Sequence)
				.Skip(skip)
				.Take(pageSize))
				.ThenInclude(s => s.TranscriptItems)

			.Include(t => t.TranscriptSegments
				.OrderBy(s => s.Sequence)
				.Skip(skip)
				.Take(pageSize))
				.ThenInclude(s => s.LearningUnits)
					.ThenInclude(lu => lu.KnowledgeMeaning)
						.ThenInclude(km => km.KnowledgeUnit)
							.ThenInclude(ku => ku.ProficiencyLevel)

			.Include(t => t.TranscriptSegments
				.OrderBy(s => s.Sequence)
				.Skip(skip)
				.Take(pageSize))
				.ThenInclude(s => s.LearningUnits)
					.ThenInclude(lu => lu.KnowledgeMeaning)
						.ThenInclude(km => km.KnowledgeUnit)
							.ThenInclude(ku => ku.KnowledgeCollection)

			.Include(t => t.TranscriptSegments
				.OrderBy(s => s.Sequence)
				.Skip(skip)
				.Take(pageSize))
				.ThenInclude(s => s.TranscriptSpeaker)
					.ThenInclude(ts => ts.Speaker)

			.Include(t => t.TranscriptSegments
				.OrderBy(s => s.Sequence)
				.Skip(skip)
				.Take(pageSize))
				.ThenInclude(s => s.Bunsetsus)
					.ThenInclude(b => b.Tokens)
						.ThenInclude(token => token.JapanesePartOfSpeech)

			.Include(t => t.TranscriptSegments
				.OrderBy(s => s.Sequence)
				.Skip(skip)
				.Take(pageSize))
				.ThenInclude(s => s.Bunsetsus)
					.ThenInclude(b => b.Tokens)
						.ThenInclude(token => token.DependencyRelationship)

			.SingleOrDefaultAsync(
				t => t.VideoId == videoId,
				cancellationToken);
	}

	public async Task<TranscriptSegmentEntity?> GetSegmentWithCurationContextByIdAsync(
		TranscriptSegmentId segmentId,
		CancellationToken cancellationToken = default)
	{
		return await _context.TranscriptSegments
			.AsNoTracking()
			.Include(ts => ts.Transcript)
				.ThenInclude(t => t.Video)
					.ThenInclude(v => v.MediaAssets)
			.Include(ts => ts.Subtitle)
			.Include(ts => ts.TranscriptSpeaker)
				.ThenInclude(sp => sp!.Speaker)
			.Include(ts => ts.LearningUnits)
				.ThenInclude(lu => lu.KnowledgeMeaning)
					.ThenInclude(km => km.KnowledgeUnit)
			.Include(ts => ts.Bunsetsus)
				.ThenInclude(b => b.Tokens)
			.AsSplitQuery()
			.FirstOrDefaultAsync(ts => ts.Id == segmentId, cancellationToken);
	}

	public async Task<IReadOnlyList<TranscriptSegmentEntity>> GetOverlappingSegmentsWithLearningUnitsAsync(
		VideoId videoId,
		TimeSpan rangeStart,
		TimeSpan rangeEnd,
		CancellationToken cancellationToken = default)
	{
		return await _context.TranscriptSegments
			.AsNoTracking()
			.Include(ts => ts.LearningUnits)
				.ThenInclude(lu => lu.KnowledgeMeaning)
					.ThenInclude(km => km.KnowledgeUnit)
						.ThenInclude(ku => ku.ProficiencyLevel)
			.Where(ts => ts.Transcript.VideoId == videoId
				&& ts.StartTime <= rangeEnd
				&& ts.EndTime >= rangeStart)
			.OrderBy(ts => ts.Sequence)
			.AsSplitQuery()
			.ToListAsync(cancellationToken);
	}

	public async Task<bool> SegmentExistsInPublishedCuratedVideoAsync(
		TranscriptSegmentId segmentId,
		CancellationToken cancellationToken = default)
	{
		return await _context.TranscriptSegments
			.AsNoTracking()
			.AnyAsync(
				ts => ts.Id == segmentId
					&& ts.Transcript.Video.SourceType == VideoSource.Curated
					&& ts.Transcript.Video.Status == VideoStatus.Ready,
				cancellationToken);
	}

	public async Task<IReadOnlyDictionary<Guid, TranscriptSegmentMediaInfo>> GetSegmentsWithMediaByIdsAsync(
		IReadOnlyCollection<Guid> segmentIds,
		CancellationToken cancellationToken = default)
	{
		if (segmentIds is null || segmentIds.Count == 0)
		{
			return new Dictionary<Guid, TranscriptSegmentMediaInfo>();
		}

		var typedIds = segmentIds.Where(id => id != Guid.Empty).Distinct().Select(TranscriptSegmentId.From).ToList();
		if (typedIds.Count == 0)
		{
			return new Dictionary<Guid, TranscriptSegmentMediaInfo>();
		}

		var segments = await _context.TranscriptSegments
			.AsNoTracking()
			.Where(ts => typedIds.Contains(ts.Id))
			.Include(ts => ts.Subtitle)
			.Include(ts => ts.Transcript)
				.ThenInclude(t => t.Video)
					.ThenInclude(v => v.MediaAssets)
			.Include(ts => ts.LearningUnits)
			.AsSplitQuery()
			.ToListAsync(cancellationToken);

		var result = new Dictionary<Guid, TranscriptSegmentMediaInfo>(segments.Count);
		foreach (var seg in segments)
		{
			var video = seg.Transcript?.Video;
			if (video is null)
			{
				continue;
			}

			var videoAsset = video.MediaAssets
				.FirstOrDefault(a => a.AssetType == MediaAssetType.Video);

			var luSpans = seg.LearningUnits
				.Select(lu => new TranscriptSegmentLearningUnitSpan(
					lu.KnowledgeMeaningId.Value,
					lu.StartTokenIndex,
					lu.EndTokenIndex,
					lu.DetectionMethod))
				.ToList();

			result[seg.Id.Value] = new TranscriptSegmentMediaInfo(
				seg.Id.Value,
				video.Id.Value,
				video.Title,
				videoAsset?.StorageKey,
				video.SourceUrl,
				seg.StartTime,
				seg.EndTime,
				seg.Text,
				seg.Subtitle?.Text,
				luSpans);
		}

		return result;
	}

	public async Task<IReadOnlyDictionary<Guid, TranscriptSegmentTimingInfo>> GetSegmentTimingsByIdsAsync(
		IReadOnlyCollection<Guid> segmentIds,
		CancellationToken cancellationToken = default)
	{
		if (segmentIds is null || segmentIds.Count == 0)
		{
			return new Dictionary<Guid, TranscriptSegmentTimingInfo>();
		}

		var typedIds = segmentIds.Where(id => id != Guid.Empty).Distinct().Select(TranscriptSegmentId.From).ToList();
		if (typedIds.Count == 0)
		{
			return new Dictionary<Guid, TranscriptSegmentTimingInfo>();
		}

		var rows = await _context.TranscriptSegments
			.AsNoTracking()
			.Where(ts => typedIds.Contains(ts.Id))
			.Select(ts => new
			{
				SegmentId = ts.Id.Value,
				VideoId = ts.Transcript.VideoId.Value,
				ts.StartTime,
				ts.EndTime
			})
			.ToListAsync(cancellationToken);

		return rows.ToDictionary(
			x => x.SegmentId,
			x => new TranscriptSegmentTimingInfo(x.SegmentId, x.VideoId, x.StartTime, x.EndTime));
	}
}
