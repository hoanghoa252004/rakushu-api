using MediatR;
using Rakushu.Application.Abstractions.Infrastructure.Clock;
using Rakushu.Application.Abstractions.Infrastructure.Configuration;
using Rakushu.Application.Abstractions.Persistence.Queries;
using Rakushu.Application.Common.Time;
using Rakushu.Application.Usecases.Analytics.Finance;
using Rakushu.Domain.Common.Results;

namespace Rakushu.Application.Usecases.Analytics.Admin.GetAdminDashboard;

internal sealed class GetAdminDashboardHandler
	: IRequestHandler<GetAdminDashboardQuery, Result<AdminDashboardAnalyticsDto>>
{
	private readonly IAdminAnalyticsQueryService _adminAnalyticsQueryService;
	private readonly ISystemConfigurationProvider _systemConfigurationProvider;
	private readonly ISystemClock _systemClock;

	public GetAdminDashboardHandler(
		IAdminAnalyticsQueryService adminAnalyticsQueryService,
		ISystemConfigurationProvider systemConfigurationProvider,
		ISystemClock systemClock)
	{
		_adminAnalyticsQueryService = adminAnalyticsQueryService;
		_systemConfigurationProvider = systemConfigurationProvider;
		_systemClock = systemClock;
	}

	public async Task<Result<AdminDashboardAnalyticsDto>> Handle(
		GetAdminDashboardQuery request,
		CancellationToken cancellationToken)
	{
		var timeZone = AnalyticsTimeZoneHelper.ResolveTimeZone(request.TimeZone);
		var canonicalTz = AnalyticsTimeZoneHelper.ResolveCanonicalTimeZoneId(request.TimeZone, timeZone);
		var utcNow = _systemClock.UtcNow;
		decimal usdToVndRate = await FinanceHelper.GetUsdToVndRateAsync(_systemConfigurationProvider, cancellationToken);
		if (usdToVndRate <= 0)
			usdToVndRate = 25000m;

		var result = await _adminAnalyticsQueryService.GetAdminDashboardAsync(
			request.Period ?? "month",
			timeZone,
			canonicalTz,
			usdToVndRate,
			utcNow,
			cancellationToken);

		return Result.Success(result);
	}
}
