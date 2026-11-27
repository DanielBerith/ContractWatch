using ContractWatch.Domain.Counterparties;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ContractWatch.Infrastructure.Persistence.Configurations;

internal sealed class CounterpartyConfiguration : IEntityTypeConfiguration<Counterparty>
{
    public void Configure(EntityTypeBuilder<Counterparty> builder)
    {
        builder.ToTable("Counterparties");
        builder.ConfigureAggregateRoot();

        builder.Property(c => c.Name).HasMaxLength(Counterparty.NameMaxLength).IsRequired();
        builder.Property(c => c.NormalizedName).HasMaxLength(Counterparty.NameMaxLength).IsRequired();
        builder.Property(c => c.ContactName).HasMaxLength(Counterparty.ContactNameMaxLength);
        builder.Property(c => c.ContactEmail).HasMaxLength(Counterparty.EmailMaxLength);

        builder.HasIndex(c => c.NormalizedName).IsUnique();
    }
}
