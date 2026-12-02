using Rakushu.Domain.Common;

namespace Rakushu.Domain.Entities.Analytics.CloudBilling;

public sealed class CloudBillingRecordId : StronglyTypedId<Guid>
{
	private CloudBillingRecordId(Guid value) : base(value)
	{
	}

	public static CloudBillingRecordId Create() => new(Guid.NewGuid());

	public static CloudBillingRecordId From(Guid value) => new(value);
}
