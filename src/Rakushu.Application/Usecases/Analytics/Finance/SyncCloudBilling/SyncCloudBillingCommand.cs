using MediatR;
using Microsoft.Extensions.Logging;
using Rakushu.Application.Abstractions.Infrastructure.Billing;
using Rakushu.Application.Abstractions.Infrastructure.Clock;
using Rakushu.Application.Common.Time;
using Rakushu.Domain.Common.Contract;
using Rakushu.Domain.Common.Errors;
using Rakushu.Domain.Common.Results;

namespace Rakushu.Application.Usecases.Analytics.Finance.SyncCloudBilling;

/// <summary>
/// Fetches AWS / Azure billing data and stores it in the database so the finance analytics APIs
/// don't call the cloud providers on every request. Returns the number of synced years.
/// </summary>
public sealed record SyncCloudBillingCommand : IRequest<Result<int>>;

public static class SyncCloudBillingErrors
{
	public static Error AlreadySyncedToday(DateOnly date) => Error.Validation(
		"CloudBilling.AlreadySyncedToday",
		$"Dữ liệu billing đã được đồng bộ trong ngày {date:dd/MM/yyyy}. Vui lòng thực hiện lại vào ngày hôm sau.");

	public static Error SyncFailed(string message) => Error.Failure(
		"CloudBilling.SyncFailed",
		$"Không thể đồng bộ dữ liệu billing: {message}");
}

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
		var timeZone = AnalyticsTimeZoneHelper.ResolveTimeZone(null);
		var today = AnalyticsTimeZoneHelper.ToLocalDate(now, timeZone);

		var lastSyncedAt = await snapshotStore.GetLastSyncedAtAsync(cancellationToken);
		if (lastSyncedAt is not null && AnalyticsTimeZoneHelper.ToLocalDate(lastSyncedAt.Value, timeZone) == today)
			return Result.Failure<int>(SyncCloudBillingErrors.AlreadySyncedToday(today));

		// In January, also refresh December of the previous year so it gets its final figures.
		var periods = new List<CloudBillingPeriod>();
		if (now.Month == 1)
			periods.Add(new CloudBillingPeriod(now.Year - 1, [12]));
		periods.Add(new CloudBillingPeriod(now.Year, Enumerable.Range(1, now.Month).ToList()));

		IReadOnlyList<CloudBillingPeriodData> data;
		try
		{
			data = await billingClient.FetchAsync(periods, cancellationToken);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception ex)
		{
			logger.LogError(ex, "Failed to fetch cloud billing data.");
			return Result.Failure<int>(SyncCloudBillingErrors.SyncFailed(ex.Message));
		}

		var saved = await unitOfWork.ExecuteAsync(async () =>
		{
			foreach (var period in data)
				await snapshotStore.ReplaceAsync(period.Year, period.Months, period.Costs, period.Usages, now, cancellationToken);
			return Result.Success();
		}, cancellationToken);

		if (saved.IsFailure)
			return Result.Failure<int>(saved.Error);

		logger.LogInformation("Synced cloud billing data for {Count} period(s).", data.Count);
		return Result.Success(data.Count);
	}
}
