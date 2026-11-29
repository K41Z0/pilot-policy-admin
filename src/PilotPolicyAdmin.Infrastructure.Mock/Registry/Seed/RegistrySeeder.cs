using PilotPolicyAdmin.Application.Abstractions;
using PilotPolicyAdmin.Application.Registry;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.Infrastructure.Mock.Registry.Seed;

/// <summary>
/// Installs the seeded book of the pilot: the policies of <see cref="SeedPolicies"/> are written through the
/// same use cases a reader's policy goes through, once, when the registry is empty
/// (docs/phase2-domain.md §5).
/// </summary>
/// <remarks>
/// <para>
/// The seeder is a bootstrap of the mock, not a second way to write a policy: it replays each seeded content
/// as the issued draft it describes, registers it, and then applies the endorsement and the cancellation the
/// policy has undergone. Nothing here prices a version, validates a content or numbers a policy — the
/// application and the domain do all of it, which is why the book cannot drift from the model.
/// </para>
/// <para>
/// A registry that holds one policy is not seeded: the seed is a first load, and a reload — or a registry a
/// reader has written to — is left as it is. Nothing is ever overwritten, and a policy the seed cannot write
/// stops the installation with the reason, which the composition root reports.
/// </para>
/// </remarks>
public sealed class RegistrySeeder
{
    private readonly IPolicyRepository _registry;
    private readonly ILineCatalog _catalog;
    private readonly IClock _clock;
    private readonly RegisterIssuedPolicy _register;
    private readonly ApplyEndorsement _endorse;
    private readonly CancelPolicy _cancel;

    /// <summary>Creates the seeder.</summary>
    /// <param name="registry">The registry the book is written to.</param>
    /// <param name="catalog">The catalog the lines of the book are read from.</param>
    /// <param name="clock">The clock the day of the book comes from.</param>
    /// <param name="register">The use case that writes an issued policy.</param>
    /// <param name="endorse">The use case that writes an amendment.</param>
    /// <param name="cancel">The use case that ends the cover of a policy.</param>
    /// <exception cref="ArgumentNullException">A dependency is null.</exception>
    public RegistrySeeder(
        IPolicyRepository registry,
        ILineCatalog catalog,
        IClock clock,
        RegisterIssuedPolicy register,
        ApplyEndorsement endorse,
        CancelPolicy cancel)
    {
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(register);
        ArgumentNullException.ThrowIfNull(endorse);
        ArgumentNullException.ThrowIfNull(cancel);

        _registry = registry;
        _catalog = catalog;
        _clock = clock;
        _register = register;
        _endorse = endorse;
        _cancel = cancel;
    }

    /// <summary>Installs the seeded book, unless the registry already holds a policy.</summary>
    /// <param name="cancellationToken">The cancellation of the caller.</param>
    /// <returns>Success, or the reason the book was not installed.</returns>
    public async ValueTask<Result> SeedAsync(CancellationToken cancellationToken = default)
    {
        Result<PolicyRegistryPage> holding = await _registry.ListAsync(
            PolicyRegistryQuery.All,
            _clock.Today,
            cancellationToken);
        if (holding.IsFailure)
        {
            return Result.Failure(holding.Error!);
        }

        if (holding.Value.Total > 0)
        {
            return Result.Success();
        }

        foreach (SeedPolicy seed in SeedPolicies.For(_clock.Today))
        {
            Result installed = await InstallAsync(seed, cancellationToken);
            if (installed.IsFailure)
            {
                return installed;
            }
        }

        return Result.Success();
    }

    /// <summary>Writes one policy of the book: its first version, and the changes it has undergone.</summary>
    private async ValueTask<Result> InstallAsync(SeedPolicy seed, CancellationToken cancellationToken)
    {
        LineDefinition? line = _catalog.Lines
            .Where(candidate => string.Equals(candidate.Code, seed.LobCode, StringComparison.Ordinal))
            .MaxBy(candidate => candidate.CatalogVersion);
        if (line is null)
        {
            return Result.Failure(Error.Of(
                RegistryRuleCodes.CatalogUnknown,
                $"No catalog version of {seed.LobCode} is registered."));
        }

        Result<IssuedPolicy> record = seed.Record(line.CatalogVersion);
        if (record.IsFailure)
        {
            return Result.Failure(record.Error!);
        }

        Result<Policy> draft = seed.Content.ToDraft(record.Value, line);
        if (draft.IsFailure)
        {
            return Result.Failure(draft.Error!);
        }

        Result<IssuedPolicy> registered = await _register.ExecuteAsync(
            draft.Value,
            RegistryJournalText.NewBusiness,
            RegistryJournalText.Operator,
            cancellationToken);
        if (registered.IsFailure)
        {
            return Result.Failure(registered.Error!);
        }

        if (seed.Endorsement is { } endorsement)
        {
            Result endorsed = await EndorseAsync(seed, endorsement, cancellationToken);
            if (endorsed.IsFailure)
            {
                return endorsed;
            }
        }

        if (seed.Cancellation is { } cancellation)
        {
            Result<OpenedPolicy> cancelled = await _cancel.ExecuteAsync(
                seed.PolicyId,
                cancellation.Reason,
                reasonText: null,
                cancellation.Description,
                RegistryJournalText.Operator,
                cancellationToken);
            if (cancelled.IsFailure)
            {
                return Result.Failure(cancelled.Error!);
            }
        }

        return Result.Success();
    }

    /// <summary>Applies the amendment a seeded policy has undergone.</summary>
    private async ValueTask<Result> EndorseAsync(
        SeedPolicy seed,
        SeedEndorsement endorsement,
        CancellationToken cancellationToken)
    {
        EndorsementRequest request = new()
        {
            Items =
            [
                new EndorsementItem
                {
                    ChangeType = endorsement.ChangeType,
                    Action = endorsement.Action,
                    TargetId = endorsement.TargetId,
                    Description = endorsement.Description,
                },
            ],
            Content = endorsement.Content,
            Reason = endorsement.Reason,
            Description = endorsement.Description,
            CreatedBy = RegistryJournalText.Operator,
        };

        Result<OpenedPolicy> endorsed = await _endorse.ExecuteAsync(seed.PolicyId, request, cancellationToken);
        return endorsed.IsFailure ? Result.Failure(endorsed.Error!) : Result.Success();
    }
}
