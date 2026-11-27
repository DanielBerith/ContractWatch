using ContractWatch.Domain.Contracts;
using ContractWatch.Domain.Counterparties;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ContractWatch.Infrastructure.Persistence.Configurations;

internal sealed class ContractConfiguration : IEntityTypeConfiguration<Contract>
{
    public void Configure(EntityTypeBuilder<Contract> builder)
    {
        builder.ToTable("Contracts");
        builder.ConfigureAggregateRoot();

        builder.Property(c => c.Title).HasMaxLength(Contract.TitleMaxLength).IsRequired();
        builder.Property(c => c.Reference).HasMaxLength(Contract.ReferenceMaxLength);
        builder.Property(c => c.Description).HasMaxLength(Contract.DescriptionMaxLength);
        builder.Property(c => c.NoticeNote).HasMaxLength(Contract.NoteMaxLength);
        builder.Property(c => c.TerminationReason).HasMaxLength(Contract.NoteMaxLength);
        builder.Property(c => c.Status).HasConversion<string>().HasMaxLength(20);

        builder.ComplexProperty(c => c.Owner, owner =>
        {
            owner.Property(o => o.Name).HasColumnName("OwnerName").HasMaxLength(ContractOwner.NameMaxLength).IsRequired();
            owner.Property(o => o.Email).HasColumnName("OwnerEmail").HasMaxLength(ContractOwner.EmailMaxLength).IsRequired();
        });

        builder.ComplexProperty(c => c.Value, value =>
        {
            value.Property(v => v.Amount).HasColumnName("ValueAmount").HasPrecision(18, 2);
            value.Property(v => v.Currency).HasColumnName("ValueCurrency").HasMaxLength(3).IsRequired();
        });

        builder.ComplexProperty(c => c.RenewalTerms, terms =>
        {
            terms.Property(t => t.AutoRenew).HasColumnName("AutoRenew");
            terms.Property(t => t.RenewalLengthMonths).HasColumnName("RenewalLengthMonths");
            terms.Property(t => t.NoticePeriodDays).HasColumnName("NoticePeriodDays");
        });

        builder.HasOne<Counterparty>()
            .WithMany()
            .HasForeignKey(c => c.CounterpartyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(c => c.Renewals)
            .WithOne()
            .HasForeignKey(r => r.ContractId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(c => c.Renewals).UsePropertyAccessMode(PropertyAccessMode.Field);

        // The daily job and the deadlines endpoint filter on these.
        builder.HasIndex(c => new { c.Status, c.EndDate });
        builder.HasIndex(c => new { c.Status, c.NoticeDeadline });
    }
}

internal sealed class RenewalHistoryEntryConfiguration : IEntityTypeConfiguration<RenewalHistoryEntry>
{
    public void Configure(EntityTypeBuilder<RenewalHistoryEntry> builder)
    {
        builder.ToTable("ContractRenewals");
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Ignore(r => r.NewStartDate);
        builder.HasIndex(r => new { r.ContractId, r.RenewalNumber }).IsUnique();
    }
}
