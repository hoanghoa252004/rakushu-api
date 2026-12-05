using Microsoft.EntityFrameworkCore;
using Rakushu.Application.Abstractions.Infrastructure.Billing;
using Rakushu.Domain.Entities.Analytics.CloudBilling;

namespace Rakushu.Persistence.Repositories;

/// <summary>
/// Serves billing data from the snapshot tables populated daily by the cloud billing sync worker.
/// </summary>
internal sealed class CloudBillingSnapshotService(RakushuDbContext db) : ICloudBillingService, ICloudBillingSnapshotStore
{
	public async Task<IReadOnlyList<CloudServiceMonthlyCost>> GetMonthlyCostsAsync(
		int year,
		IReadOnlyCollection<int> months,
		CancellationToken cancellationToken = default)
	{
		var monthList = months.ToList();
		var rows = await db.CloudCostRecords
			.AsNoTracking()
			.Where(r => r.Year == year && monthList.Contains(r.Month))
			.ToListAsync(cancellationToken);

		return rows
			.Select(r => new CloudServiceMonthlyCost(
				Enum.Parse<CloudProvider>(r.Provider), r.ServiceName, r.Month, r.Cost, r.Currency))
			.ToList();
	}

	public async Task<IReadOnlyList<CloudUsageLine>> GetServiceUsageAsync(
		ExternalService service,
		int year,
		IReadOnlyCollection<int> months,
		CancellationToken cancellationToken = default)
	{
		var serviceName = service.ToString();
		var monthList = months.ToList();
		var rows = await db.CloudUsageRecords
			.AsNoTracking()
			.Where(r => r.Service == serviceName && r.Year == year && monthList.Contains(r.Month))
			.ToListAsync(cancellationToken);

		return rows
			.Select(r => new CloudUsageLine(r.Month, r.UsageType, r.Quantity, r.Unit, r.Cost, r.Currency))
			.ToList();
	}

	public async Task<DateTimeOffset?> GetLastSyncedAtAsync(CancellationToken cancellationToken = default)
		=> await db.CloudCostRecords
			.AsNoTracking()
			.MaxAsync(r => (DateTimeOffset?)r.SyncedAt, cancellationToken);

	public async Task ReplaceAsync(
		int year,
		IReadOnlyCollection<int> months,
		IReadOnlyList<CloudServiceMonthlyCost> costs,
		IReadOnlyDictionary<ExternalService, IReadOnlyList<CloudUsageLine>> usages,
		DateTimeOffset syncedAt,
		CancellationToken cancellationToken = default)
	{
		var monthList = months.ToList();

		await db.CloudCostRecords
			.Where(r => r.Year == year && monthList.Contains(r.Month))
			.ExecuteDeleteAsync(cancellationToken);

		await db.CloudUsageRecords
			.Where(r => r.Year == year && monthList.Contains(r.Month))
			.ExecuteDeleteAsync(cancellationToken);

		db.CloudCostRecords.AddRange(costs.Select(c => CloudCostRecord.Create(
			c.Provider.ToString(), c.ServiceName, year, c.Month, c.Cost, c.Currency, syncedAt)));

		db.CloudUsageRecords.AddRange(usages.SelectMany(u => u.Value.Select(l => CloudUsageRecord.Create(
			u.Key.ToString(), year, l.Month, l.UsageType, l.Quantity, l.Unit, l.Cost, l.Currency, syncedAt))));
	}
}
