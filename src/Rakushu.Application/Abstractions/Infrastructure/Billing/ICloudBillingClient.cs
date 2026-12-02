namespace Rakushu.Application.Abstractions.Infrastructure.Billing;

/// <summary>Calls the AWS Cost Explorer / Azure Cost Management APIs directly.</summary>
public interface ICloudBillingClient
{
	Task<IReadOnlyList<CloudServiceMonthlyCost>> GetMonthlyCostsAsync(
		int year,
		IReadOnlyCollection<int> months,
		CancellationToken cancellationToken = default);

	Task<IReadOnlyList<CloudUsageLine>> GetServiceUsageAsync(
		ExternalService service,
		int year,
		IReadOnlyCollection<int> months,
		CancellationToken cancellationToken = default);
}

/// <summary>Persists billing snapshots fetched from the cloud providers.</summary>
public interface ICloudBillingSnapshotStore
{
	/// <summary>Replaces all stored cost / usage rows of the given year and months.</summary>
	Task ReplaceAsync(
		int year,
		IReadOnlyCollection<int> months,
		IReadOnlyList<CloudServiceMonthlyCost> costs,
		IReadOnlyDictionary<ExternalService, IReadOnlyList<CloudUsageLine>> usages,
		DateTimeOffset syncedAt,
		CancellationToken cancellationToken = default);
}
