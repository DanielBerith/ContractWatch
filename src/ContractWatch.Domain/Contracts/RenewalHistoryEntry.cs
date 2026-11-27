using ContractWatch.Domain.Common;

namespace ContractWatch.Domain.Contracts;

/// <summary>One automatic renewal of a contract. Part of the <see cref="Contract"/> aggregate.</summary>
public sealed class RenewalHistoryEntry : Entity
{
    private RenewalHistoryEntry()
    {
    }

    internal RenewalHistoryEntry(Guid contractId, int renewalNumber, DateOnly previousEndDate, DateOnly newEndDate, DateOnly renewedOn)
    {
        Id = Guid.CreateVersion7();
        ContractId = contractId;
        RenewalNumber = renewalNumber;
        PreviousEndDate = previousEndDate;
        NewEndDate = newEndDate;
        RenewedOn = renewedOn;
    }

    public Guid ContractId { get; private set; }

    /// <summary>1 for the first renewal, 2 for the second, and so on.</summary>
    public int RenewalNumber { get; private set; }

    public DateOnly PreviousEndDate { get; private set; }

    public DateOnly NewStartDate => PreviousEndDate.AddDays(1);

    public DateOnly NewEndDate { get; private set; }

    /// <summary>
    /// The business date on which the renewal was processed. Later than <see cref="NewStartDate"/>
    /// when processing caught up after downtime.
    /// </summary>
    public DateOnly RenewedOn { get; private set; }
}
