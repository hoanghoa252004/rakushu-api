using Rakushu.Application.Usecases.Analytics.Admin;
using Rakushu.Application.Usecases.Analytics.Admin.GetAdminDashboard;

namespace Rakushu.Application.Abstractions.Persistence.Queries;

public interface IAdminAnalyticsQueryService
{
	Task<AdminMaterialsAnalyticsDto> GetAdminMaterialsAnalyticsAsync(
		int daysWindow,
		DateTimeOffset utcNow,
		CancellationToken cancellationToken = default);

	Task<AdminDashboardAnalyticsDto> GetAdminDashboardAsync(
		string period,
		TimeZoneInfo timeZone,
		string canonicalTimeZoneId,
		decimal usdToVndRate,
		DateTimeOffset utcNow,
		CancellationToken cancellationToken = default);
}
