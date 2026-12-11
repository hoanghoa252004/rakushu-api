using System.Text.Json;
using Rakushu.Domain.Entities.Srs.SavedItem;

namespace Rakushu.Domain.Entities.Srs.FlashcardSession.FlashcardSessionCard;

public sealed class FlashcardSessionCard
{
	public FlashcardSessionId FlashcardSessionId { get; private set; } = null!;
	public SavedItemId SavedItemId { get; private set; } = null!;
	public string? SegmentIdsJson { get; private set; }

	// Navigation Properties
	public FlashcardSession FlashcardSession { get; private set; } = null!;
	public SavedItem.SavedItem SavedItem { get; private set; } = null!;

	private FlashcardSessionCard() { }

	public bool HasSegmentSnapshot => SegmentIdsJson is not null;

	public static FlashcardSessionCard Create(
		FlashcardSessionId sessionId,
		SavedItemId savedItemId,
		string? segmentIdsJson = null)
	{
		return new FlashcardSessionCard
		{
			FlashcardSessionId = sessionId,
			SavedItemId = savedItemId,
			SegmentIdsJson = segmentIdsJson
		};
	}

	public static string SerializeSegmentIds(IEnumerable<Guid>? segmentIds)
	{
		if (segmentIds is null)
		{
			return "[]";
		}

		var seen = new HashSet<Guid>();
		var formatted = new List<string>();
		foreach (var id in segmentIds)
		{
			if (id != Guid.Empty && seen.Add(id))
			{
				formatted.Add(id.ToString("D"));
			}
		}

		return JsonSerializer.Serialize(formatted);
	}

	public IReadOnlyList<Guid> GetSnapshotSegmentIds()
	{
		if (string.IsNullOrWhiteSpace(SegmentIdsJson))
		{
			return [];
		}

		try
		{
			using var doc = JsonDocument.Parse(SegmentIdsJson);
			if (doc.RootElement.ValueKind != JsonValueKind.Array)
			{
				return [];
			}

			var result = new List<Guid>();
			var seen = new HashSet<Guid>();
			foreach (var element in doc.RootElement.EnumerateArray())
			{
				if (element.ValueKind == JsonValueKind.String
					&& Guid.TryParse(element.GetString(), out var guid)
					&& guid != Guid.Empty
					&& seen.Add(guid))
				{
					result.Add(guid);
				}
			}

			return result;
		}
		catch (JsonException)
		{
			return [];
		}
	}
}
