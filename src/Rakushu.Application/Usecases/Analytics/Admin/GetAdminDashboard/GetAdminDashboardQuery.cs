using MediatR;
using Rakushu.Domain.Common.Results;

namespace Rakushu.Application.Usecases.Analytics.Admin.GetAdminDashboard;

public sealed record GetAdminDashboardQuery(
	string? Period = "month",
	string? TimeZone = null) : IRequest<Result<AdminDashboardAnalyticsDto>>;
