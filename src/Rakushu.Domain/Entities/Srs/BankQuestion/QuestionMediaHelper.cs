using System.Text.Json;

namespace Rakushu.Domain.Entities.Srs.BankQuestion;

public static class QuestionMediaHelper
{
	public const string VideoClozeCode = "VIDEO_CLOZE";
	public const string AudioDictationCode = "AUDIO_DICTATION";

	public static string ResolveMediaType(string? questionTypeCode)
	{
		if (string.IsNullOrWhiteSpace(questionTypeCode))
		{
			return "NONE";
		}

		var normalized = questionTypeCode.Trim().ToUpperInvariant();
		return normalized switch
		{
			VideoClozeCode => "VIDEO",
			AudioDictationCode => "AUDIO",
			_ => "NONE"
		};
	}

	public static bool IsMediaQuestionType(string? questionTypeCode)
	{
		return ResolveMediaType(questionTypeCode) != "NONE";
	}

	public static Guid? ExtractSegmentId(string? rawMediaMetadataJson)
	{
		if (string.IsNullOrWhiteSpace(rawMediaMetadataJson))
		{
			return null;
		}

		try
		{
			using var doc = JsonDocument.Parse(rawMediaMetadataJson);
			var root = doc.RootElement;
			if (root.ValueKind != JsonValueKind.Object)
			{
				return null;
			}

			if (TryReadGuidProperty(root, "segmentId", out var segId)
				|| TryReadGuidProperty(root, "segment_id", out segId)
				|| TryReadGuidProperty(root, "transcriptSegmentId", out segId))
			{
				return segId;
			}

			return null;
		}
		catch
		{
			return null;
		}
	}

	public static string? BuildMinimalMediaMetadataJson(Guid? segmentId)
	{
		if (!segmentId.HasValue || segmentId.Value == Guid.Empty)
		{
			return null;
		}

		return $"{{\"segmentId\":\"{segmentId.Value:D}\"}}";
	}

	public static string? NormalizeMediaMetadataJson(string? rawMediaMetadataJson)
	{
		return BuildMinimalMediaMetadataJson(ExtractSegmentId(rawMediaMetadataJson));
	}

	private static bool TryReadGuidProperty(JsonElement root, string propertyName, out Guid guid)
	{
		guid = Guid.Empty;
		if (!root.TryGetProperty(propertyName, out var prop) || prop.ValueKind != JsonValueKind.String)
		{
			return false;
		}

		var raw = prop.GetString();
		return !string.IsNullOrWhiteSpace(raw) && Guid.TryParse(raw.Trim(), out guid) && guid != Guid.Empty;
	}
}
