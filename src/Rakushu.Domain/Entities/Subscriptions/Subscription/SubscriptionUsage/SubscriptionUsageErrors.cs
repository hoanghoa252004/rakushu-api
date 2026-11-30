using Rakushu.Domain.Common.Errors;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Rakushu.Domain.Entities.Subscriptions.Subscription.SubscriptionUsage;

public static class SubscriptionUsageErrors
{
	public static readonly Error AlreadyExpired = Error.Validation(
		"SUBSCRIPTION_USAGE.ALREADY_EXPIRED",
		"Subscription usage has already expired.");
	public static readonly Error AlreadyCanceled = Error.Validation(
		"SUBSCRIPTION_USAGE.ALREADY_CANCELED",
		"Subscription usage has already been canceled.");
	public static readonly Error NoActiveSubscription = Error.Validation(
		"SUBSCRIPTION_USAGE.NO_ACTIVE_SUBSCRIPTION",
		"You do not have any valid subscription.");
	public static readonly Error NotAvailable = Error.Validation(
		"SUBSCRIPTION_USAGE.NOT_AVAILABLE",
		"Your subscription does not include a valid usage for this feature.");
	public static readonly Error QuotaExceeded = Error.Validation(
		"SUBSCRIPTION_USAGE.QUOTA_EXCEEDED",
		"You have reached the usage limit of this feature.");
	public static readonly Error InviteeQuotaUnavailable = Error.Validation(
		"SUBSCRIPTION_USAGE.INVITEE_QUOTA_UNAVAILABLE",
		"The invited learner has no remaining subscription usage to join a shadowing session.");
}