using Rakushu.Application.Abstractions.Infrastructure.Clock;
using Rakushu.Domain.Common.Results;
using Rakushu.Domain.Entities.Identity.User;
using Rakushu.Domain.Entities.Subscriptions.Entitlement;
using Rakushu.Domain.Entities.Subscriptions.Subscription;
using Rakushu.Domain.Entities.Subscriptions.Subscription.SubscriptionUsage;

using SubscriptionUsageEntity = Rakushu.Domain.Entities.Subscriptions.Subscription.SubscriptionUsage.SubscriptionUsage;

namespace Rakushu.Application.Usecases.Subscription.SubscriptionUsage;

public interface ISubscriptionUsageGuard
{
	// Checks that the user has a valid subscription with remaining quota for the feature.
	Task<Result> CheckAsync(UserId userId, LimitUnit unit, CancellationToken cancellationToken = default);

	// Checks and increments the usage. Must be called inside a unit of work so the change is saved.
	Task<Result> ConsumeAsync(UserId userId, LimitUnit unit, CancellationToken cancellationToken = default);
}

internal sealed class SubscriptionUsageGuard(
	ISubscriptionRepository subscriptionRepository,
	ISystemClock systemClock) : ISubscriptionUsageGuard
{
	public async Task<Result> CheckAsync(UserId userId, LimitUnit unit, CancellationToken cancellationToken = default)
	{
		var found = await FindUsageAsync(userId, unit, systemClock.UtcNow, cancellationToken);
		return found.IsFailure ? Result.Failure(found.Error) : Result.Success();
	}

	public async Task<Result> ConsumeAsync(UserId userId, LimitUnit unit, CancellationToken cancellationToken = default)
	{
		var now = systemClock.UtcNow;
		var found = await FindUsageAsync(userId, unit, now, cancellationToken);
		if (found.IsFailure)
			return Result.Failure(found.Error);

		return found.Value.Consume(now);
	}

	private async Task<Result<SubscriptionUsageEntity>> FindUsageAsync(
		UserId userId, LimitUnit unit, DateTimeOffset now, CancellationToken cancellationToken)
	{
		var subscriptions = await subscriptionRepository.GetActiveByUserAsync(userId, now, cancellationToken);
		if (subscriptions.Count == 0)
			return Result.Failure<SubscriptionUsageEntity>(SubscriptionUsageErrors.NoActiveSubscription);

		var availableUsages = subscriptions
			.SelectMany(s =>
			{
				var featureIds = s.Plan.Entitlements
					.Where(e => e.IsEnabled && e.LimitUnit == unit)
					.Select(e => e.FeatureId)
					.ToHashSet();

				return s.SubscriptionUsages.Where(u => featureIds.Contains(u.FeatureId) && u.IsAvailableAt(now));
			})
			.ToList();

		if (availableUsages.Count == 0)
			return Result.Failure<SubscriptionUsageEntity>(SubscriptionUsageErrors.NotAvailable);

		var usage = availableUsages
			.Where(u => u.HasRemainingQuota)
			.OrderBy(u => u.PeriodEnd)
			.FirstOrDefault();

		return usage is null
			? Result.Failure<SubscriptionUsageEntity>(SubscriptionUsageErrors.QuotaExceeded)
			: Result.Success(usage);
	}
}
