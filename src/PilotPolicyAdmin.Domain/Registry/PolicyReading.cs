namespace PilotPolicyAdmin.Domain.Registry;

/// <summary>
/// How a policy reads on a day (docs/phase2-domain.md §4.3).
/// </summary>
/// <remarks>
/// A reading is not a status: it is computed from the status, the term and the cancellation, and never
/// stored. A term that ends does not change the status of the policy — it is still issued and still in
/// the registry — and a cancelled policy is read as cancelled whether or not its term has run.
/// </remarks>
public enum PolicyReading
{
    /// <summary>Issued, and the term has not started yet.</summary>
    NotYetEffective = 0,

    /// <summary>Issued, and the day is inside the term.</summary>
    InForce = 1,

    /// <summary>Issued, and the term has ended. The policy is still in the registry and read-only in practice.</summary>
    TermEnded = 2,

    /// <summary>The cover was ended by a cancellation; the policy stays in the registry.</summary>
    Cancelled = 3,
}
