namespace Rakushu.Application.Abstractions.Infrastructure.Billing;

/// <summary>Calls the AWS Cost Explorer / Azure Cost Management APIs directly.</summary>
public interface ICloudBillingClient
{
	/// <summary>
	/// Fetches costs and service usage of all periods. Azure is queried only once for the whole range
	/// (Cost Management throttles repeated queries with 429).
	/// </summary>
	Task<IReadOnlyList<CloudBillingPeriodData>> FetchAsync(
		IReadOnlyList<CloudBillingPeriod> periods,
		CancellationToken cancellationToken = default);
}

public sealed record CloudBillingPeriod(int Year, IReadOnlyCollection<int> Months);

public sealed record CloudBillingPeriodData(
	int Year,
	IReadOnlyCollection<int> Months,
	IReadOnlyList<CloudServiceMonthlyCost> Costs,
	IReadOnlyDictionary<ExternalService, IReadOnlyList<CloudUsageLine>> Usages);

/// <summary>Persists billing snapshots fetched from the cloud providers.</summary>
public interface ICloudBillingSnapshotStore
{
	/// <summary>Time of the most recent sync, or null when billing was never synced.</summary>
	Task<DateTimeOffset?> GetLastSyncedAtAsync(CancellationToken cancellationToken = default);
	/// <summary>Replaces all stored cost / usage rows of the given year and months.</summary>
	Task ReplaceAsync(
		int year,
		IReadOnlyCollection<int> months,
		IReadOnlyList<CloudServiceMonthlyCost> costs,
		IReadOnlyDictionary<ExternalService, IReadOnlyList<CloudUsageLine>> usages,
		DateTimeOffset syncedAt,
		CancellationToken cancellationToken = default);
}
