using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Rakushu.Application.Abstractions.Infrastructure.Billing;
using Rakushu.Application.Abstractions.Infrastructure.Configuration;
using Rakushu.Domain.Entities.Configuration.SystemConfiguration;

namespace Rakushu.Infrastructure.Billing;

/// <summary>Reads real Azure billing data through the Azure Cost Management Query REST API (service principal auth).</summary>
internal sealed class AzureCostManagementBillingClient
{
	private const string ManagementBaseUrl = "https://management.azure.com";
	private const string ApiVersion = "2023-03-01";
	private const string SpeechServiceName = "Cognitive Services";

	private readonly HttpClient _httpClient;
	private readonly ISystemConfigurationProvider _config;

	public AzureCostManagementBillingClient(HttpClient httpClient, ISystemConfigurationProvider config)
	{
		_httpClient = httpClient;
		_config = config;
	}

	/// <summary>
	/// Queries Azure Cost Management once for the whole range of the periods (grouped by service and meter),
	/// then derives both the monthly service costs and the Azure Speech usage lines from that single result.
	/// </summary>
	public async Task<AzureBillingData> GetBillingAsync(
		IReadOnlyList<CloudBillingPeriod> periods,
		CancellationToken cancellationToken)
	{
		var wanted = periods
			.SelectMany(p => p.Months.Select(m => (p.Year, Month: m)))
			.ToHashSet();
		if (wanted.Count == 0)
			return new AzureBillingData([], []);

		var first = wanted.Min(w => new DateTime(w.Year, w.Month, 1, 0, 0, 0, DateTimeKind.Utc));
		var last = wanted.Max(w => new DateTime(w.Year, w.Month, 1, 0, 0, 0, DateTimeKind.Utc));

		var rows = (await QueryAsync(first, last.AddMonths(1).AddSeconds(-1), cancellationToken))
			.Where(r => wanted.Contains((r.Year, r.Month)))
			.ToList();

		var costs = rows
			.GroupBy(r => (r.Year, r.Month, r.ServiceName, r.Currency))
			.Select(g => (g.Key.Year, new CloudServiceMonthlyCost(
				CloudProvider.Azure, g.Key.ServiceName, g.Key.Month, g.Sum(r => r.Cost), g.Key.Currency)))
			.ToList();

		var speech = rows
			.Where(r => string.Equals(r.ServiceName, SpeechServiceName, StringComparison.OrdinalIgnoreCase))
			.Select(r => (r.Year, new CloudUsageLine(r.Month, r.Meter, r.Quantity, null, r.Cost, r.Currency)))
			.ToList();

		return new AzureBillingData(costs, speech);
	}

	private async Task<List<(int Year, int Month, string ServiceName, string Meter, decimal Cost, string Currency, decimal Quantity)>> QueryAsync(
		DateTime from,
		DateTime to,
		CancellationToken cancellationToken)
	{
		var result = new List<(int, int, string, string, decimal, string, decimal)>();

		var subscriptionId = await _config.GetStringAsync(SystemConfigurationKey.AzureSettings_SubscriptionId, cancellationToken);
		var accessToken = await GetAccessTokenAsync(cancellationToken);

		var body = new Dictionary<string, object?>
		{
			["type"] = "ActualCost",
			["timeframe"] = "Custom",
			["timePeriod"] = new { from = from.ToString("o"), to = to.ToString("o") },
			["dataset"] = new Dictionary<string, object?>
			{
				["granularity"] = "Monthly",
				["aggregation"] = new
				{
					totalCost = new { name = "Cost", function = "Sum" },
					totalQuantity = new { name = "UsageQuantity", function = "Sum" }
				},
				["grouping"] = new[]
				{
					new { type = "Dimension", name = "ServiceName" },
					new { type = "Dimension", name = "Meter" }
				}
			}
		};

		string? url = $"{ManagementBaseUrl}/subscriptions/{subscriptionId}/providers/Microsoft.CostManagement/query?api-version={ApiVersion}";

		// A single query; only follows nextLink when Azure splits the result into pages.
		while (!string.IsNullOrEmpty(url))
		{
			using var response = await SendQueryAsync(url, body, accessToken, cancellationToken);

			using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
			var properties = json.RootElement.GetProperty("properties");

			var columns = properties.GetProperty("columns")
				.EnumerateArray()
				.Select((c, i) => (Name: c.GetProperty("name").GetString() ?? string.Empty, Index: i))
				.ToDictionary(c => c.Name, c => c.Index, StringComparer.OrdinalIgnoreCase);

			foreach (var row in properties.GetProperty("rows").EnumerateArray())
			{
				var values = row.EnumerateArray().ToList();
				var (year, month) = ReadBillingMonth(values[columns["BillingMonth"]]);

				result.Add((
					year,
					month,
					columns.TryGetValue("ServiceName", out var svcIdx) ? values[svcIdx].ToString() : "Unknown",
					columns.TryGetValue("Meter", out var meterIdx) ? values[meterIdx].ToString() : "Unknown",
					columns.TryGetValue("Cost", out var costIdx) ? values[costIdx].GetDecimal() : 0m,
					columns.TryGetValue("Currency", out var curIdx) ? values[curIdx].GetString() ?? "USD" : "USD",
					columns.TryGetValue("UsageQuantity", out var qtyIdx) ? values[qtyIdx].GetDecimal() : 0m));
			}

			url = properties.TryGetProperty("nextLink", out var next) && next.ValueKind == JsonValueKind.String
				? next.GetString()
				: null;
		}

		return result;
	}

	private async Task<HttpResponseMessage> SendQueryAsync(
		string url,
		object body,
		string accessToken,
		CancellationToken cancellationToken)
	{
		const int maxAttempts = 3;
		for (var attempt = 1; ; attempt++)
		{
			using var request = new HttpRequestMessage(HttpMethod.Post, url)
			{
				Content = JsonContent.Create(body, options: new JsonSerializerOptions { DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull })
			};
			request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

			var response = await _httpClient.SendAsync(request, cancellationToken);
			if (response.StatusCode != HttpStatusCode.TooManyRequests || attempt >= maxAttempts)
			{
				response.EnsureSuccessStatusCode();
				return response;
			}

			// Respect the throttling window Azure asks for before retrying the same page.
			var retryAfter = response.Headers.RetryAfter?.Delta
				?? ReadRetryAfterSeconds(response)
				?? TimeSpan.FromSeconds(30);
			response.Dispose();
			await Task.Delay(retryAfter, cancellationToken);
		}
	}

	private static TimeSpan? ReadRetryAfterSeconds(HttpResponseMessage response)
	{
		foreach (var header in new[] { "x-ms-ratelimit-microsoft.costmanagement-entity-retry-after", "x-ms-ratelimit-microsoft.costmanagement-qpu-retry-after" })
		{
			if (response.Headers.TryGetValues(header, out var values)
				&& int.TryParse(values.FirstOrDefault(), out var seconds))
				return TimeSpan.FromSeconds(seconds);
		}

		return null;
	}

	private async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
	{
		var tenantId = await _config.GetStringAsync(SystemConfigurationKey.AzureSettings_TenantId, cancellationToken);
		var clientId = await _config.GetStringAsync(SystemConfigurationKey.AzureSettings_ClientId, cancellationToken);
		var clientSecret = await _config.GetStringAsync(SystemConfigurationKey.AzureSettings_ClientSecret, cancellationToken);

		using var content = new FormUrlEncodedContent(new Dictionary<string, string>
		{
			["grant_type"] = "client_credentials",
			["client_id"] = clientId,
			["client_secret"] = clientSecret,
			["scope"] = $"{ManagementBaseUrl}/.default"
		});

		using var response = await _httpClient.PostAsync(
			$"https://login.microsoftonline.com/{tenantId}/oauth2/v2.0/token", content, cancellationToken);
		response.EnsureSuccessStatusCode();

		using var json = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);

		return json.RootElement.GetProperty("access_token").GetString()
			?? throw new InvalidOperationException("Azure access token was not returned.");
	}

	private static (int Year, int Month) ReadBillingMonth(JsonElement value)
	{
		// BillingMonth is returned as "2026-04-01T00:00:00" (string) or 20260401 (number).
		if (value.ValueKind == JsonValueKind.Number)
		{
			var number = value.GetInt32();
			return (number / 10000, number / 100 % 100);
		}

		var date = DateTime.Parse(value.GetString()!, CultureInfo.InvariantCulture);
		return (date.Year, date.Month);
	}
}

internal sealed record AzureBillingData(
	IReadOnlyList<(int Year, CloudServiceMonthlyCost Cost)> Costs,
	IReadOnlyList<(int Year, CloudUsageLine Line)> SpeechUsages);
