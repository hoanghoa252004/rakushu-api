using Microsoft.EntityFrameworkCore;
using Rakushu.Application.Common.Time;
using Rakushu.Application.Usecases.Analytics.Admin.GetAdminDashboard;
using Rakushu.Domain.Entities.Identity.Role;
using Rakushu.Domain.Entities.Subscriptions.Payment;
using Rakushu.Domain.Entities.Subscriptions.Subscription;

namespace Rakushu.Persistence.Queries;

internal sealed partial class AdminAnalyticsQueryService
{
	public async Task<AdminDashboardAnalyticsDto> GetAdminDashboardAsync(
		string period,
		TimeZoneInfo timeZone,
		string canonicalTimeZoneId,
		decimal usdToVndRate,
		DateTimeOffset utcNow,
		CancellationToken cancellationToken = default)
	{
		var (normalizedPeriod, currentWindow, previousWindow) = AnalyticsTimeZoneHelper.GetAdminPeriodWindow(
			period, timeZone, canonicalTimeZoneId, utcNow);

		var completedPayments = await _context.Payments
			.AsNoTracking()
			.Where(p => p.Status == PaymentStatus.Completed)
			.Select(p => new
			{
				UserId = p.UserId.Value,
				PlanId = p.PlanId.Value,
				p.Amount,
				Currency = p.Currency.ToString(),
				PaidAt = p.UpdatedAt
			})
			.ToListAsync(cancellationToken);

		var plans = await _context.Plans
			.AsNoTracking()
			.OrderBy(p => p.Price)
			.Select(p => new
			{
				PlanId = p.Id.Value,
				p.Code,
				p.Name,
				p.JapaneseName,
				BillingCycle = p.BillingCycle.ToString(),
				p.Price,
				Currency = p.Currency.ToString(),
				p.IsActive
			})
			.ToListAsync(cancellationToken);

		var activeSubscriptions = await _context.Subscriptions
			.AsNoTracking()
			.Where(s => s.Status == SubscriptionStatus.Active
				&& s.StartAt <= utcNow
				&& s.EndAt > utcNow
				&& (s.PaymentId != null || s.Plan.Price > 0m))
			.Select(s => new
			{
				UserId = s.UserId.Value,
				PlanId = s.PlanId.Value
			})
			.ToListAsync(cancellationToken);

		var learnerCreatedDates = await _context.Users
			.AsNoTracking()
			.Where(u => u.Role.Code == RoleCodes.Learner)
			.Select(u => u.CreatedAt)
			.ToListAsync(cancellationToken);

		decimal ToVnd(decimal amount, string currency) =>
			string.Equals(currency, "VND", StringComparison.OrdinalIgnoreCase)
				? amount
				: Math.Round(amount * usdToVndRate, 0, MidpointRounding.AwayFromZero);

		var periodPayments = completedPayments
			.Where(p => p.PaidAt >= currentWindow.WindowStartUtc && p.PaidAt <= currentWindow.WindowEndUtc)
			.ToList();
		var previousPayments = completedPayments
			.Where(p => p.PaidAt >= previousWindow.WindowStartUtc && p.PaidAt < previousWindow.WindowEndUtc)
			.ToList();

		decimal cumulativeRevenueVnd = completedPayments.Sum(p => ToVnd(p.Amount, p.Currency));
		decimal periodRevenueVnd = periodPayments.Sum(p => ToVnd(p.Amount, p.Currency));
		decimal previousPeriodRevenueVnd = previousPayments.Sum(p => ToVnd(p.Amount, p.Currency));

		int periodTx = periodPayments.Count;
		int prevTx = previousPayments.Count;

		int totalLearners = learnerCreatedDates.Count;
		int periodNewLearners = learnerCreatedDates.Count(d => d >= currentWindow.WindowStartUtc && d <= currentWindow.WindowEndUtc);
		int prevNewLearners = learnerCreatedDates.Count(d => d >= previousWindow.WindowStartUtc && d < previousWindow.WindowEndUtc);

		int activePayingLearners = activeSubscriptions.Select(s => s.UserId).Distinct().Count();
		int periodPayingLearners = periodPayments.Select(p => p.UserId).Distinct().Count();
		decimal? arpuVnd = periodPayingLearners > 0
			? Math.Round(periodRevenueVnd / periodPayingLearners, 0, MidpointRounding.AwayFromZero)
			: null;

		var currencyRows = completedPayments
			.GroupBy(p => p.Currency.ToUpperInvariant())
			.Select(g =>
			{
				var inPeriod = g.Where(x => x.PaidAt >= currentWindow.WindowStartUtc && x.PaidAt <= currentWindow.WindowEndUtc).ToList();
				decimal cumAmt = g.Sum(x => x.Amount);
				decimal perAmt = inPeriod.Sum(x => x.Amount);
				return new AdminCurrencyRevenueDto(
					g.Key,
					g.Count(),
					inPeriod.Count,
					cumAmt,
					perAmt,
					ToVnd(cumAmt, g.Key),
					ToVnd(perAmt, g.Key));
			})
			.OrderByDescending(x => x.CumulativeAmountVnd)
			.ToList();

		var planBreakdown = plans
			.Where(p => p.Price > 0m || activeSubscriptions.Any(s => s.PlanId == p.PlanId) || completedPayments.Any(pay => pay.PlanId == p.PlanId))
			.Select(plan =>
			{
				var planCumPayments = completedPayments.Where(p => p.PlanId == plan.PlanId).ToList();
				var planPeriodPayments = periodPayments.Where(p => p.PlanId == plan.PlanId).ToList();
				decimal planPeriodVnd = planPeriodPayments.Sum(p => ToVnd(p.Amount, p.Currency));
				decimal planCumVnd = planCumPayments.Sum(p => ToVnd(p.Amount, p.Currency));
				decimal share = periodRevenueVnd > 0m
					? Math.Round(planPeriodVnd / periodRevenueVnd * 100m, 1, MidpointRounding.AwayFromZero)
					: 0m;

				return new AdminPlanRevenueBreakdownDto(
					plan.PlanId,
					plan.Code,
					plan.Name,
					plan.JapaneseName,
					plan.BillingCycle,
					plan.Price,
					plan.Currency,
					activeSubscriptions.Where(s => s.PlanId == plan.PlanId).Select(s => s.UserId).Distinct().Count(),
					planPeriodPayments.Select(p => p.UserId).Distinct().Count(),
					planPeriodPayments.Count,
					planPeriodVnd,
					planCumVnd,
					share);
			})
			.OrderByDescending(x => x.PeriodRevenueVnd)
			.ThenByDescending(x => x.ActiveSubscribers)
			.ToList();

		var endMonthStart = new DateOnly(currentWindow.EndLocalDate.Year, currentWindow.EndLocalDate.Month, 1);
		var monthlySeries = new List<AdminMonthlyRevenuePointDto>(8);
		for (int i = 7; i >= 0; i--)
		{
			var monthDate = endMonthStart.AddMonths(-i);
			var (mStartUtc, _) = AnalyticsTimeZoneHelper.GetUtcBoundsForLocalDate(monthDate, timeZone);
			var (mEndUtc, _) = AnalyticsTimeZoneHelper.GetUtcBoundsForLocalDate(monthDate.AddMonths(1), timeZone);
			var mPayments = completedPayments.Where(p => p.PaidAt >= mStartUtc && p.PaidAt < mEndUtc).ToList();

			monthlySeries.Add(new AdminMonthlyRevenuePointDto(
				monthDate.Year,
				monthDate.Month,
				$"T{monthDate.Month}",
				$"{monthDate.Year:D4}-{monthDate.Month:D2}",
				mPayments.Sum(p => ToVnd(p.Amount, p.Currency)),
				mPayments.Count,
				mPayments.Select(p => p.UserId).Distinct().Count()));
		}

		return new AdminDashboardAnalyticsDto(
			normalizedPeriod,
			currentWindow.TimeZoneId,
			currentWindow.WindowStartUtc,
			currentWindow.WindowEndUtc,
			previousWindow.WindowStartUtc,
			previousWindow.WindowEndUtc,
			"VND",
			usdToVndRate,
			cumulativeRevenueVnd,
			periodRevenueVnd,
			previousPeriodRevenueVnd,
			CalculateGrowthPercent(periodRevenueVnd, previousPeriodRevenueVnd),
			completedPayments.Count,
			periodTx,
			prevTx,
			CalculateGrowthPercent(periodTx, prevTx),
			totalLearners,
			periodNewLearners,
			prevNewLearners,
			CalculateGrowthPercent(periodNewLearners, prevNewLearners),
			activePayingLearners,
			periodPayingLearners,
			arpuVnd,
			currencyRows,
			planBreakdown,
			monthlySeries,
			utcNow);
	}

	private static decimal? CalculateGrowthPercent(decimal current, decimal previous)
	{
		if (previous == 0m)
			return null;

		return Math.Round((current - previous) / previous * 100m, 1, MidpointRounding.AwayFromZero);
	}
}
