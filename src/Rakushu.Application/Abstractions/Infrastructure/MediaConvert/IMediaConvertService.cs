namespace Rakushu.Application.Abstractions.Infrastructure.AudioClips;

public interface IMediaConvertService
{
	/// <summary>
	/// Extracts the [start, end] audio range of the source media into a new clip and returns its storage key.
	/// </summary>
	Task<string> ExtractClipAsync(
		string sourceKey,
		string outputKeyWithoutExtension,
		TimeSpan start,
		TimeSpan end,
		CancellationToken cancellationToken);

	/// <summary>Creates a clip-extraction job tagged with jobLogId user metadata, without waiting for it. Returns the MediaConvert job id.</summary>
	Task<string> CreateClipJobAsync(
		Guid jobLogId,
		string sourceKey,
		string outputKeyWithoutExtension,
		TimeSpan start,
		TimeSpan end,
		CancellationToken cancellationToken);

	/// <summary>Gets clip jobs by MediaConvert job id (keyed by job log id), pacing the requests to avoid throttling.</summary>
	Task<IReadOnlyList<NormalizeJobInfo>> GetClipJobsAsync(
		IReadOnlyDictionary<Guid, string> jobIdsByLogId,
		CancellationToken cancellationToken);

	Task<string> NormalizeForSpeechAssessmentAsync(
	string sourceKey,
	string outputKeyWithoutExtension,
	CancellationToken cancellationToken);

	/// <summary>Creates a normalize-to-WAV job tagged with jobLogId user metadata, without waiting for it. Returns the MediaConvert job id.</summary>
	Task<string> CreateNormalizeJobAsync(
		Guid jobLogId,
		string sourceKey,
		string outputKeyWithoutExtension,
		CancellationToken cancellationToken);

	/// <summary>Gets normalize jobs by MediaConvert job id (key = jobLogId, value = external job id).</summary>
	Task<IReadOnlyList<NormalizeJobInfo>> GetNormalizeJobsAsync(
		IReadOnlyDictionary<Guid, string> jobIdsByLogId,
		CancellationToken cancellationToken);
}

public enum NormalizeJobStatus
{
	InProgress,
	Complete,
	Failed
}

public sealed record NormalizeJobInfo(Guid JobLogId, NormalizeJobStatus Status, string? Error, string? JobId = null, string? RawResponse = null);
