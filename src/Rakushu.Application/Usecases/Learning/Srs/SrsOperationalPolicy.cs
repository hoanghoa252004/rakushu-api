using Rakushu.Application.Abstractions.Infrastructure.Configuration;
using Rakushu.Application.Common.Time;
using Rakushu.Domain.Entities.Configuration.SystemConfiguration;

namespace Rakushu.Application.Usecases.Learning.Srs;

public sealed record SrsOperationalLimits(
	int MaxItemsPerSession,
	int MaxDailySavedItems,
	int MaxOverdueItemsBeforeSaveBlock);

public static class SrsOperationalPolicy
{
	public const int DefaultMaxItemsPerSession = 30;
	public const int DefaultMaxDailySavedItems = 30;
	public const int DefaultMaxOverdueItemsBeforeSaveBlock = 50;

	public static async Task<SrsOperationalLimits> GetLimitsAsync(
		ISystemConfigurationProvider? configurationProvider,
		CancellationToken cancellationToken = default)
	{
		if (configurationProvider is null)
		{
			return new SrsOperationalLimits(
				DefaultMaxItemsPerSession,
				DefaultMaxDailySavedItems,
				DefaultMaxOverdueItemsBeforeSaveBlock);
		}

		var maxItemsPerSession = Math.Max(
			0,
			await configurationProvider.GetIntOrDefaultAsync(
				SystemConfigurationKey.Operation_SrsMaxItemsPerSession,
				DefaultMaxItemsPerSession,
				cancellationToken));

		var maxDailySavedItems = Math.Max(
			0,
			await configurationProvider.GetIntOrDefaultAsync(
				SystemConfigurationKey.Operation_SrsMaxDailySavedItems,
				DefaultMaxDailySavedItems,
				cancellationToken));

		var maxOverdueBeforeSaveBlock = Math.Max(
			0,
			await configurationProvider.GetIntOrDefaultAsync(
				SystemConfigurationKey.Operation_SrsMaxOverdueItemsBeforeSaveBlock,
				DefaultMaxOverdueItemsBeforeSaveBlock,
				cancellationToken));

		return new SrsOperationalLimits(
			maxItemsPerSession,
			maxDailySavedItems,
			maxOverdueBeforeSaveBlock);
	}

	/// <summary>
	/// Mandatory overdue rule: preselect the oldest eligible overdue items up to the
	/// per-session limit. A limit of 0 means unlimited.
	/// </summary>
	public static int CalculateMandatoryOverdueCount(int maxItemsPerSession, int totalEligibleOverdueCount)
	{
		if (totalEligibleOverdueCount <= 0)
		{
			return 0;
		}

		if (maxItemsPerSession <= 0)
		{
			return totalEligibleOverdueCount;
		}

		return Math.Min(maxItemsPerSession, totalEligibleOverdueCount);
	}

	public static IReadOnlyList<Guid> GetMissingMandatoryOverdueItemIds(
		IEnumerable<Guid> selectedItemIds,
		IEnumerable<Guid> mandatoryOverdueItemIds)
	{
		var selectedIds = selectedItemIds.ToHashSet();
		return mandatoryOverdueItemIds
			.Where(id => !selectedIds.Contains(id))
			.Distinct()
			.ToList();
	}

	public static (DateTimeOffset TodayStartUtc, DateTimeOffset TodayEndUtc) GetLocalTodayUtcBounds(
		DateTimeOffset utcNow,
		string? timeZoneId = null)
	{
		var timeZone = AnalyticsTimeZoneHelper.ResolveTimeZone(timeZoneId);
		var localToday = AnalyticsTimeZoneHelper.GetLocalToday(utcNow, timeZone);
		return AnalyticsTimeZoneHelper.GetUtcBoundsForLocalDate(localToday, timeZone);
	}
}
