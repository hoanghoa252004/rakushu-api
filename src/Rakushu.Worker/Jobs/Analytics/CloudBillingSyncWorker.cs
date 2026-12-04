using MediatR;
using Rakushu.Application.Usecases.Analytics.Finance.SyncCloudBilling;

namespace Rakushu.Worker.Jobs.Analytics;

/// <summary>Syncs AWS / Azure billing data into the database every 1 minute.</summary>
public sealed class CloudBillingSyncWorker(
	IServiceScopeFactory scopeFactory,
	ILogger<CloudBillingSyncWorker> logger) : BackgroundService
{
	private static readonly TimeSpan Interval = TimeSpan.FromMinutes(60*24);

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		logger.LogInformation("Cloud billing sync worker started.");

		while (!stoppingToken.IsCancellationRequested)
		{
			try
			{
				await using var scope = scopeFactory.CreateAsyncScope();
				var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();

				var result = await mediator.Send(new SyncCloudBillingCommand(), stoppingToken);

				if (result.IsFailure)
					logger.LogError("Cloud billing sync failed: {Error}", result.Error);
				else
					logger.LogInformation("Synced cloud billing data for {Count} year(s).", result.Value);
			}
			catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
			{
				break;
			}
			catch (Exception ex)
			{
				logger.LogError(ex, "Unexpected error while syncing cloud billing data.");
			}

			try
			{
				await Task.Delay(Interval, stoppingToken);
			}
			catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
			{
				break;
			}
		}
	}
}
