namespace Rakushu.Application.Usecases.Analytics.Admin.GetAdminDashboard;

public sealed record AdminCurrencyRevenueDto(
	string Currency,
	int TotalTransactions,
	int PeriodTransactions,
	decimal CumulativeAmount,
	decimal PeriodAmount,
	decimal CumulativeAmountVnd,
	decimal PeriodAmountVnd);

public sealed record AdminPlanRevenueBreakdownDto(
	Guid PlanId,
	string PlanCode,
	string PlanName,
	string JapaneseName,
	string BillingCycle,
	decimal PlanPrice,
	string PlanCurrency,
	int ActiveSubscribers,
	int PeriodPayingUsers,
	int PeriodTransactions,
	decimal PeriodRevenueVnd,
	decimal CumulativeRevenueVnd,
	decimal RevenueSharePercent);

public sealed record AdminMonthlyRevenuePointDto(
	int Year,
	int Month,
	string Label,
	string PeriodKey,
	decimal RevenueVnd,
	int SuccessfulTransactions,
	int UniquePayingLearners);

public sealed record AdminDashboardAnalyticsDto(
	string Period,
	string TimeZone,
	DateTimeOffset WindowStartUtc,
	DateTimeOffset WindowEndUtc,
	DateTimeOffset PreviousWindowStartUtc,
	DateTimeOffset PreviousWindowEndUtc,
	string Currency,
	decimal UsdToVndRate,
	decimal CumulativeRevenueVnd,
	decimal PeriodRevenueVnd,
	decimal PreviousPeriodRevenueVnd,
	decimal? RevenueGrowthPercent,
	int TotalSuccessfulTransactions,
	int PeriodSuccessfulTransactions,
	int PreviousPeriodSuccessfulTransactions,
	decimal? TransactionsGrowthPercent,
	int TotalLearners,
	int PeriodNewLearners,
	int PreviousPeriodNewLearners,
	decimal? NewLearnersGrowthPercent,
	int ActivePayingLearners,
	int PeriodPayingLearners,
	decimal? ArpuVnd,
	IReadOnlyList<AdminCurrencyRevenueDto> RevenueByCurrency,
	IReadOnlyList<AdminPlanRevenueBreakdownDto> PlanBreakdown,
	IReadOnlyList<AdminMonthlyRevenuePointDto> MonthlyRevenueSeries,
	DateTimeOffset GeneratedAt);
