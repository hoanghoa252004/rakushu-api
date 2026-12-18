namespace Rakushu.Application.Common.Time;

public sealed record AnalyticsDateWindow(
	string TimeZoneId,
	DateOnly StartLocalDate,
	DateOnly EndLocalDate,
	DateTimeOffset WindowStartUtc,
	DateTimeOffset WindowEndUtc);

public static class AnalyticsTimeZoneHelper
{
	public const string DefaultTimeZoneId = "Asia/Ho_Chi_Minh";

	public static string ResolveCanonicalTimeZoneId(string? requestedTimeZoneId, TimeZoneInfo? resolvedTimeZone = null)
	{
		var tz = resolvedTimeZone ?? ResolveTimeZone(requestedTimeZoneId);
		if (tz.HasIanaId)
			return tz.Id;

		if (TimeZoneInfo.TryConvertWindowsIdToIanaId(tz.Id, out var ianaId) && !string.IsNullOrWhiteSpace(ianaId))
			return ianaId;

		return string.IsNullOrWhiteSpace(requestedTimeZoneId) ? DefaultTimeZoneId : tz.Id;
	}

	public static AnalyticsDateWindow GetRollingCalendarDayWindow(
		int days,
		TimeZoneInfo timeZone,
		string? canonicalTimeZoneId,
		DateTimeOffset utcNow)
	{
		int normalizedDays = Math.Max(1, days);
		var endLocalDate = GetLocalToday(utcNow, timeZone);
		var startLocalDate = endLocalDate.AddDays(-(normalizedDays - 1));
		var (windowStartUtc, _) = GetUtcBoundsForLocalDate(startLocalDate, timeZone);
		var tzId = ResolveCanonicalTimeZoneId(canonicalTimeZoneId, timeZone);
		return new AnalyticsDateWindow(tzId, startLocalDate, endLocalDate, windowStartUtc, utcNow);
	}

	public static (string NormalizedPeriod, AnalyticsDateWindow Current, AnalyticsDateWindow Previous) GetAdminPeriodWindow(
		string? period,
		TimeZoneInfo timeZone,
		string? canonicalTimeZoneId,
		DateTimeOffset utcNow)
	{
		var normalized = string.IsNullOrWhiteSpace(period) ? "month" : period.Trim().ToLowerInvariant();
		var today = GetLocalToday(utcNow, timeZone);
		var tzId = ResolveCanonicalTimeZoneId(canonicalTimeZoneId, timeZone);

		DateOnly currentStart;
		DateOnly previousStart;
		DateOnly previousEndExclusive;

		switch (normalized)
		{
			case "today":
				currentStart = today;
				previousStart = today.AddDays(-1);
				previousEndExclusive = today;
				break;
			case "week":
				int offsetFromMonday = ((int)today.DayOfWeek + 6) % 7;
				currentStart = today.AddDays(-offsetFromMonday);
				previousStart = currentStart.AddDays(-7);
				previousEndExclusive = currentStart;
				break;
			case "quarter":
				int quarterStartMonth = ((today.Month - 1) / 3) * 3 + 1;
				currentStart = new DateOnly(today.Year, quarterStartMonth, 1);
				previousStart = currentStart.AddMonths(-3);
				previousEndExclusive = currentStart;
				break;
			case "year":
				currentStart = new DateOnly(today.Year, 1, 1);
				previousStart = new DateOnly(today.Year - 1, 1, 1);
				previousEndExclusive = currentStart;
				break;
			default:
				normalized = "month";
				currentStart = new DateOnly(today.Year, today.Month, 1);
				previousStart = currentStart.AddMonths(-1);
				previousEndExclusive = currentStart;
				break;
		}

		var (currentStartUtc, _) = GetUtcBoundsForLocalDate(currentStart, timeZone);
		var (prevStartUtc, _) = GetUtcBoundsForLocalDate(previousStart, timeZone);
		var (prevEndUtc, _) = GetUtcBoundsForLocalDate(previousEndExclusive, timeZone);

		var current = new AnalyticsDateWindow(tzId, currentStart, today, currentStartUtc, utcNow);
		var previous = new AnalyticsDateWindow(tzId, previousStart, previousEndExclusive.AddDays(-1), prevStartUtc, prevEndUtc);
		return (normalized, current, previous);
	}

	public static TimeZoneInfo ResolveTimeZone(string? timeZoneId)
	{
		var candidate = string.IsNullOrWhiteSpace(timeZoneId)
			? DefaultTimeZoneId
			: timeZoneId.Trim();

		if (TryFindTimeZone(candidate, out var resolved))
			return resolved;

		if (TimeZoneInfo.TryConvertIanaIdToWindowsId(candidate, out var windowsId)
			&& TryFindTimeZone(windowsId, out resolved))
		{
			return resolved;
		}

		if (TimeZoneInfo.TryConvertWindowsIdToIanaId(candidate, out var ianaId)
			&& TryFindTimeZone(ianaId, out resolved))
		{
			return resolved;
		}

		// Final fallback to Asia/Ho_Chi_Minh if an invalid timezone was passed before falling back to UTC.
		if (!string.Equals(candidate, DefaultTimeZoneId, StringComparison.OrdinalIgnoreCase))
		{
			return ResolveTimeZone(DefaultTimeZoneId);
		}

		return TimeZoneInfo.Utc;
	}

	public static DateOnly ToLocalDate(DateTimeOffset utcTimestamp, TimeZoneInfo timeZone)
	{
		var local = TimeZoneInfo.ConvertTime(utcTimestamp, timeZone);
		return DateOnly.FromDateTime(local.DateTime);
	}

	public static DateOnly GetLocalToday(DateTimeOffset utcNow, TimeZoneInfo timeZone)
		=> ToLocalDate(utcNow, timeZone);

	public static (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcBoundsForLocalDate(
		DateOnly localDate,
		TimeZoneInfo timeZone)
	{
		var startUtc = ConvertLocalMidnightToUtc(localDate, timeZone);
		var endUtc = ConvertLocalMidnightToUtc(localDate.AddDays(1), timeZone);
		return (startUtc, endUtc);
	}

	public static (DateTimeOffset StartUtc, DateTimeOffset EndUtc) GetUtcBoundsForYear(
		int year,
		TimeZoneInfo timeZone)
	{
		var startUtc = ConvertLocalMidnightToUtc(new DateOnly(year, 1, 1), timeZone);
		var endUtc = ConvertLocalMidnightToUtc(new DateOnly(year + 1, 1, 1), timeZone);
		return (startUtc, endUtc);
	}

	private static DateTimeOffset ConvertLocalMidnightToUtc(DateOnly localDate, TimeZoneInfo timeZone)
	{
		var unspecified = DateTime.SpecifyKind(localDate.ToDateTime(TimeOnly.MinValue), DateTimeKind.Unspecified);
		var offset = timeZone.GetUtcOffset(unspecified);
		return new DateTimeOffset(unspecified, offset).ToUniversalTime();
	}

	private static bool TryFindTimeZone(string id, out TimeZoneInfo timeZone)
	{
		try
		{
			timeZone = TimeZoneInfo.FindSystemTimeZoneById(id);
			return true;
		}
		catch (TimeZoneNotFoundException)
		{
			timeZone = TimeZoneInfo.Utc;
			return false;
		}
		catch (InvalidTimeZoneException)
		{
			timeZone = TimeZoneInfo.Utc;
			return false;
		}
	}
}
