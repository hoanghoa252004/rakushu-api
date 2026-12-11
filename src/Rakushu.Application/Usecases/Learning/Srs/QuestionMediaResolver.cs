using Rakushu.Application.Abstractions.Infrastructure.Storage;
using Rakushu.Domain.Entities.Material.LearningUnit;
using Rakushu.Domain.Entities.Material.Transcript;
using Rakushu.Domain.Entities.Srs.BankQuestion;

namespace Rakushu.Application.Usecases.Learning.Srs;

internal sealed class QuestionMediaResolver : IQuestionMediaResolver
{
	private readonly ITranscriptRepository _transcriptRepository;
	private readonly IStorageService _storageService;

	public QuestionMediaResolver(
		ITranscriptRepository transcriptRepository,
		IStorageService storageService)
	{
		_transcriptRepository = transcriptRepository;
		_storageService = storageService;
	}

	public async Task<ResolvedQuestionMedia> ResolveSingleAsync(
		QuestionMediaResolveItem item,
		CancellationToken cancellationToken = default)
	{
		var resolved = await ResolveBatchAsync([item], cancellationToken);
		return resolved.TryGetValue(item.Key, out var result)
			? result
			: new ResolvedQuestionMedia(QuestionMediaHelper.ResolveMediaType(item.QuestionTypeCode), null, null);
	}

	public async Task<IReadOnlyDictionary<Guid, ResolvedQuestionMedia>> ResolveBatchAsync(
		IReadOnlyCollection<QuestionMediaResolveItem> items,
		CancellationToken cancellationToken = default)
	{
		var results = new Dictionary<Guid, ResolvedQuestionMedia>(items.Count);
		if (items.Count == 0)
		{
			return results;
		}

		var parsedItems = new List<(QuestionMediaResolveItem Item, string MediaType, Guid? SegmentId)>(items.Count);
		var segmentIdsToFetch = new HashSet<Guid>();

		foreach (var item in items)
		{
			var mediaType = QuestionMediaHelper.ResolveMediaType(item.QuestionTypeCode);
			if (mediaType == "NONE")
			{
				results[item.Key] = new ResolvedQuestionMedia("NONE", null, null);
				continue;
			}

			var segmentId = QuestionMediaHelper.ExtractSegmentId(item.RawMediaMetadata);
			if (!segmentId.HasValue)
			{
				results[item.Key] = new ResolvedQuestionMedia(mediaType, null, null);
				continue;
			}

			parsedItems.Add((item, mediaType, segmentId));
			segmentIdsToFetch.Add(segmentId.Value);
		}

		if (segmentIdsToFetch.Count == 0)
		{
			return results;
		}

		var segmentsMap = await _transcriptRepository.GetSegmentsWithMediaByIdsAsync(
			segmentIdsToFetch.ToList(),
			cancellationToken);

		var presignedUrlCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

		foreach (var (item, mediaType, segmentId) in parsedItems)
		{
			if (!segmentsMap.TryGetValue(segmentId!.Value, out var seg))
			{
				results[item.Key] = new ResolvedQuestionMedia(
					mediaType,
					null,
					new QuestionMediaMetadataDto(SegmentId: segmentId.Value.ToString("D")));
				continue;
			}

			var mediaUrl = await ResolveMediaUrlAsync(seg, presignedUrlCache, cancellationToken);
			var clozeSentence = BuildClozeSentence(seg, item.KnowledgeMeaningId, item.TargetWord);

			var metadata = new QuestionMediaMetadataDto(
				StartTime: Math.Round(seg.StartTime.TotalSeconds, 3),
				EndTime: Math.Round(seg.EndTime.TotalSeconds, 3),
				SegmentId: seg.SegmentId.ToString("D"),
				TargetWord: item.TargetWord,
				Reading: item.Reading,
				FullSentence: seg.Text,
				ClozeSentence: clozeSentence,
				VietnameseSub: seg.TranslatedText,
				VideoId: seg.VideoId,
				VideoTitle: seg.VideoTitle);

			results[item.Key] = new ResolvedQuestionMedia(mediaType, mediaUrl, metadata);
		}

		return results;
	}

	private async Task<string?> ResolveMediaUrlAsync(
		TranscriptSegmentMediaInfo seg,
		IDictionary<string, string> presignedUrlCache,
		CancellationToken cancellationToken)
	{
		if (!string.IsNullOrWhiteSpace(seg.StorageKey))
		{
			if (presignedUrlCache.TryGetValue(seg.StorageKey, out var cached))
			{
				return cached;
			}

			try
			{
				var signed = await _storageService.CreatePresignedReadUrlAsync(seg.StorageKey, cancellationToken);
				presignedUrlCache[seg.StorageKey] = signed;
				return signed;
			}
			catch
			{
				return seg.SourceUrl;
			}
		}

		return !string.IsNullOrWhiteSpace(seg.SourceUrl) ? seg.SourceUrl : null;
	}

	private static string BuildClozeSentence(
		TranscriptSegmentMediaInfo seg,
		Guid? meaningId,
		string? targetWord)
	{
		var sentence = seg.Text ?? string.Empty;
		if (sentence.Length == 0)
		{
			return sentence;
		}

		if (meaningId.HasValue && meaningId.Value != Guid.Empty)
		{
			var matchingUnit = seg.LearningUnits.FirstOrDefault(lu =>
				lu.KnowledgeMeaningId == meaningId.Value
				&& lu.DetectionMethod == MatchingMethod.KnowledgeMatching
				&& lu.StartTokenIndex >= 0
				&& lu.EndTokenIndex > lu.StartTokenIndex
				&& lu.EndTokenIndex <= sentence.Length);

			if (matchingUnit is not null)
			{
				return string.Concat(
					sentence.AsSpan(0, matchingUnit.StartTokenIndex),
					" ( ? ) ",
					sentence.AsSpan(matchingUnit.EndTokenIndex));
			}
		}

		var trimmedTarget = targetWord?.Trim();
		if (!string.IsNullOrEmpty(trimmedTarget) && sentence.Contains(trimmedTarget, StringComparison.Ordinal))
		{
			var index = sentence.IndexOf(trimmedTarget, StringComparison.Ordinal);
			return string.Concat(
				sentence.AsSpan(0, index),
				" ( ? ) ",
				sentence.AsSpan(index + trimmedTarget.Length));
		}

		return sentence;
	}
}
