using FluentValidation;

namespace Rakushu.Application.Usecases.Analytics.Admin.GetAdminDashboard;

internal sealed class GetAdminDashboardValidator : AbstractValidator<GetAdminDashboardQuery>
{
	private static readonly string[] AllowedPeriods = ["today", "week", "month", "quarter", "year"];

	public GetAdminDashboardValidator()
	{
		RuleFor(x => x.Period)
			.Must(p => string.IsNullOrWhiteSpace(p)
				|| AllowedPeriods.Contains(p.Trim().ToLowerInvariant(), StringComparer.Ordinal))
			.WithMessage("Period must be one of: today, week, month, quarter, year.");
	}
}
