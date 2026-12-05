using Rakushu.Application.Abstractions.Infrastructure.Billing;

namespace Rakushu.Infrastructure.Billing;

internal sealed class CloudBillingService : ICloudBillingClient
{
	private readonly AwsCostExplorerBillingClient _aws;
	private readonly AzureCostManagementBillingClient _azure;

	public CloudBillingService(AwsCostExplorerBillingClient aws, AzureCostManagementBillingClient azure)
	{
		_aws = aws;
		_azure = azure;
	}

	public async Task<IReadOnlyList<CloudBillingPeriodData>> FetchAsync(
		IReadOnlyList<CloudBillingPeriod> periods,
		CancellationToken cancellationToken = default)
	{
		// One Azure query for the whole range, done once (not per period / per service).
		var azure = await _azure.GetBillingAsync(periods, cancellationToken);

		var result = new List<CloudBillingPeriodData>();
		foreach (var period in periods)
		{
			var awsCosts = await _aws.GetMonthlyCostsAsync(period.Year, period.Months, cancellationToken);

			var usages = new Dictionary<ExternalService, IReadOnlyList<CloudUsageLine>>();
			foreach (var service in Enum.GetValues<ExternalService>())
			{
				usages[service] = service == ExternalService.AzureSpeech
					? azure.SpeechUsages.Where(u => u.Year == period.Year && period.Months.Contains(u.Line.Month)).Select(u => u.Line).ToList()
					: await _aws.GetServiceUsageAsync(service, period.Year, period.Months, cancellationToken);
			}

			var azureCosts = azure.Costs.Where(c => c.Year == period.Year && period.Months.Contains(c.Cost.Month)).Select(c => c.Cost);
			result.Add(new CloudBillingPeriodData(period.Year, period.Months, [.. awsCosts, .. azureCosts], usages));
		}

		return result;
	}
}
