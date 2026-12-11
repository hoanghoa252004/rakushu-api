namespace Rakushu.Application.Usecases.Learning.Srs;

public sealed record QuestionMediaResolveItem(
	Guid Key,
	string? QuestionTypeCode,
	string? RawMediaMetadata,
	Guid? KnowledgeMeaningId = null,
	string? TargetWord = null,
	string? Reading = null);

public sealed record ResolvedQuestionMedia(
	string MediaType,
	string? MediaUrl,
	QuestionMediaMetadataDto? MediaMetadata);

public interface IQuestionMediaResolver
{
	Task<ResolvedQuestionMedia> ResolveSingleAsync(
		QuestionMediaResolveItem item,
		CancellationToken cancellationToken = default);

	Task<IReadOnlyDictionary<Guid, ResolvedQuestionMedia>> ResolveBatchAsync(
		IReadOnlyCollection<QuestionMediaResolveItem> items,
		CancellationToken cancellationToken = default);
}
