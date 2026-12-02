using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Rakushu.Domain.Entities.Analytics.CloudBilling;

namespace Rakushu.Persistence.Configurations.Analytics;

internal sealed class CloudCostRecordConfiguration : IEntityTypeConfiguration<CloudCostRecord>
{
	public void Configure(EntityTypeBuilder<CloudCostRecord> builder)
	{
		builder.ToTable("cloud_cost_records", "analytics");

		builder.HasKey(x => x.Id);
		builder.Property(x => x.Id)
			.HasConversion(id => id.Value, value => CloudBillingRecordId.From(value));

		builder.Property(x => x.Provider).HasMaxLength(30).IsRequired();
		builder.Property(x => x.ServiceName).HasMaxLength(255).IsRequired();
		builder.Property(x => x.Year).IsRequired();
		builder.Property(x => x.Month).IsRequired();
		builder.Property(x => x.Cost).HasPrecision(18, 6).IsRequired();
		builder.Property(x => x.Currency).HasMaxLength(10).IsRequired();
		builder.Property(x => x.SyncedAt).IsRequired();

		builder.HasIndex(x => new { x.Year, x.Month });
	}
}

internal sealed class CloudUsageRecordConfiguration : IEntityTypeConfiguration<CloudUsageRecord>
{
	public void Configure(EntityTypeBuilder<CloudUsageRecord> builder)
	{
		builder.ToTable("cloud_usage_records", "analytics");

		builder.HasKey(x => x.Id);
		builder.Property(x => x.Id)
			.HasConversion(id => id.Value, value => CloudBillingRecordId.From(value));

		builder.Property(x => x.Service).HasMaxLength(50).IsRequired();
		builder.Property(x => x.Year).IsRequired();
		builder.Property(x => x.Month).IsRequired();
		builder.Property(x => x.UsageType).HasMaxLength(255).IsRequired();
		builder.Property(x => x.Quantity).HasPrecision(24, 6).IsRequired();
		builder.Property(x => x.Unit).HasMaxLength(100);
		builder.Property(x => x.Cost).HasPrecision(18, 6).IsRequired();
		builder.Property(x => x.Currency).HasMaxLength(10).IsRequired();
		builder.Property(x => x.SyncedAt).IsRequired();

		builder.HasIndex(x => new { x.Service, x.Year, x.Month });
	}
}
