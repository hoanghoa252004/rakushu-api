using Rakushu.Domain.Entities.Material.LearningUnit;

namespace Rakushu.Domain.Entities.Material.Transcript;

public sealed record TranscriptSegmentLearningUnitSpan(
	Guid KnowledgeMeaningId,
	int StartTokenIndex,
	int EndTokenIndex,
	MatchingMethod DetectionMethod);

public sealed record TranscriptSegmentMediaInfo(
	Guid SegmentId,
	Guid VideoId,
	string VideoTitle,
	string? StorageKey,
	string? SourceUrl,
	TimeSpan StartTime,
	TimeSpan EndTime,
	string Text,
	string? TranslatedText,
	IReadOnlyList<TranscriptSegmentLearningUnitSpan> LearningUnits);

public sealed record TranscriptSegmentTimingInfo(
	Guid SegmentId,
	Guid VideoId,
	TimeSpan StartTime,
	TimeSpan EndTime);
