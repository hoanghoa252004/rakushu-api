using Rakushu.Domain.Common;

namespace Rakushu.Domain.Entities.Analytics.CloudBilling;

/// <summary>
/// Snapshot of the monthly cost of one cloud service (AWS / Azure), synced daily by the worker.
/// </summary>
public sealed class CloudCostRecord : Entity<CloudBillingRecordId>
{
	public string Provider { get; private set; } = null!;
	public string ServiceName { get; private set; } = null!;
	public int Year { get; private set; }
	public int Month { get; private set; }
	public decimal Cost { get; private set; }
	public string Currency { get; private set; } = null!;
	public DateTimeOffset SyncedAt { get; private set; }

	private CloudCostRecord() { }

	public static CloudCostRecord Create(
		string provider,
		string serviceName,
		int year,
		int month,
		decimal cost,
		string currency,
		DateTimeOffset syncedAt)
		=> new()
		{
			Id = CloudBillingRecordId.Create(),
			Provider = provider,
			ServiceName = serviceName,
			Year = year,
			Month = month,
			Cost = cost,
			Currency = currency,
			SyncedAt = syncedAt
		};
}
