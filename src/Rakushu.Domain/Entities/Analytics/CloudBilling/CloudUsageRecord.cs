using Rakushu.Domain.Common;

namespace Rakushu.Domain.Entities.Analytics.CloudBilling;

/// <summary>
/// Snapshot of one usage type / meter of an external service in one month, synced daily by the worker.
/// </summary>
public sealed class CloudUsageRecord : Entity<CloudBillingRecordId>
{
	public string Service { get; private set; } = null!;
	public int Year { get; private set; }
	public int Month { get; private set; }
	public string UsageType { get; private set; } = null!;
	public decimal Quantity { get; private set; }
	public string? Unit { get; private set; }
	public decimal Cost { get; private set; }
	public string Currency { get; private set; } = null!;
	public DateTimeOffset SyncedAt { get; private set; }

	private CloudUsageRecord() { }

	public static CloudUsageRecord Create(
		string service,
		int year,
		int month,
		string usageType,
		decimal quantity,
		string? unit,
		decimal cost,
		string currency,
		DateTimeOffset syncedAt)
		=> new()
		{
			Id = CloudBillingRecordId.Create(),
			Service = service,
			Year = year,
			Month = month,
			UsageType = usageType,
			Quantity = quantity,
			Unit = unit,
			Cost = cost,
			Currency = currency,
			SyncedAt = syncedAt
		};
}
