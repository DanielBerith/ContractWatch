namespace ContractWatch.Domain.Contracts;

public enum ContractStatus
{
    /// <summary>Being prepared; not yet in force. Date rules do not apply.</summary>
    Draft = 0,

    /// <summary>In force. Renews or expires automatically when it passes its end date.</summary>
    Active = 1,

    /// <summary>Reached its end date without renewing. Terminal.</summary>
    Expired = 2,

    /// <summary>Ended early by a deliberate decision, with a recorded reason. Terminal.</summary>
    Terminated = 3,
}
