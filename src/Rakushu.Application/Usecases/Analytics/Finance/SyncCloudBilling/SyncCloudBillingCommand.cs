using MediatR;
using Microsoft.Extensions.Logging;
using Rakushu.Application.Abstractions.Infrastructure.Billing;
using Rakushu.Application.Abstractions.Infrastructure.Clock;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Common.Results;

namespace Rakushu.Application.Usecases.Analytics.Finance.SyncCloudBilling;

/// <summary>
/// Fetches AWS / Azure billing data and stores it in the database so the finance analytics APIs
/// don't call the cloud providers on every request. Returns the number of synced years.
/// </summary>
public sealed record SyncCloudBillingCommand : IRequest<Result<int>>;

internal sealed class SyncCloudBillingHandler(
	ICloudBillingClient billingClient,
	ICloudBillingSnapshotStore snapshotStore,
	IUnitOfWork unitOfWork,
	ISystemClock clock,
	ILogger<SyncCloudBillingHandler> logger)
	: IRequestHandler<SyncCloudBillingCommand, Result<int>>
{
	public async Task<Result<int>> Handle(SyncCloudBillingCommand request, CancellationToken cancellationToken)
	{
		var now = clock.UtcNow;
		var synced = 0;

		// In January, also refresh the previous year so December gets its final figures.
		var periods = new List<(int Year, IReadOnlyCollection<int> Months)>();
		if (now.Month == 1)
			periods.Add((now.Year - 1, Enumerable.Range(1, 12).ToList()));
		periods.Add((now.Year, Enumerable.Range(1, now.Month).ToList()));

		foreach (var (year, months) in periods)
		{
			try
			{
				var costs = await billingClient.GetMonthlyCostsAsync(year, months, cancellationToken);

				var usages = new Dictionary<ExternalService, IReadOnlyList<CloudUsageLine>>();
				foreach (var service in Enum.GetValues<ExternalService>())
				{
					usages[service] = await billingClient.GetServiceUsageAsync(service, year, months, cancellationToken);
				}

				await unitOfWork.ExecuteAsync(async () =>
				{
					await snapshotStore.ReplaceAsync(year, months, costs, usages, now, cancellationToken);
					return Result.Success();
				}, cancellationToken);

				synced++;
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
			{
				throw;
			}
			catch (Exception ex)
			{
				logger.LogError(ex, "Failed to sync cloud billing data for year {Year}.", year);
			}
		}

		return Result.Success(synced);
	}
}
