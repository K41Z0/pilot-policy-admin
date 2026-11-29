using System.Globalization;
using System.Resources;
using PilotPolicyAdmin.Domain.Common;
using PilotPolicyAdmin.Domain.Policies;
using PilotPolicyAdmin.Domain.Registry;

namespace PilotPolicyAdmin.UI.Services;

/// <summary>
/// The text of the user interface, by key (ARCHITECTURE.md §4.13, §4.14).
/// </summary>
/// <remarks>
/// <para>
/// Two resource sets: <c>Resources/Ui</c> is the chrome of the application — titles, fields, actions — and
/// <c>Resources/LineLabels</c> is the vocabulary of the lines, keyed by the codes the catalog publishes, so a
/// new line needs translations and no component. A component asks for a key, never for a literal.
/// </para>
/// <para>
/// A missing key fails loudly: a silent fallback to the key name would ship a screen with a code where a
/// sentence belongs. The one exception is an error code the interface does not know — that is a gap between
/// the domain and the resources, not a reason to blank the page, so it is shown as a generic sentence that
/// carries the code.
/// </para>
/// </remarks>
public sealed class UiText
{
    private static readonly ResourceManager Chrome =
        new("PilotPolicyAdmin.UI.Resources.Ui", typeof(UiText).Assembly);

    private static readonly ResourceManager Labels =
        new("PilotPolicyAdmin.UI.Resources.LineLabels", typeof(UiText).Assembly);

    private readonly LocalizationService _localization;

    /// <summary>Creates the reader over the resources of the application.</summary>
    /// <param name="localization">The language the text is read in.</param>
    /// <exception cref="ArgumentNullException">The localization service is null.</exception>
    public UiText(LocalizationService localization)
    {
        ArgumentNullException.ThrowIfNull(localization);
        _localization = localization;
    }

    /// <summary>The text of a key of the chrome of the application.</summary>
    /// <param name="key">The resource key, for example <c>action.next</c>.</param>
    public string this[string key] => Read(Chrome, key);

    /// <summary>The text of a key with its arguments.</summary>
    /// <param name="key">The resource key.</param>
    /// <param name="arguments">The arguments of the placeholders of the text.</param>
    public string Format(string key, params object?[] arguments) =>
        string.Format(_localization.Culture, Read(Chrome, key), arguments);

    /// <summary>The name of a line of business.</summary>
    /// <param name="code">The line code, for example <c>LOB_AUTO</c>.</param>
    public string Line(string code) => Read(Labels, $"line.{code}");

    /// <summary>The name of a coverage of a line.</summary>
    /// <param name="code">The coverage code, for example <c>AUTO_LIAB_BI</c>.</param>
    public string Coverage(string code) => Read(Labels, $"coverage.{code}");

    /// <summary>The wording of an underwriting question.</summary>
    /// <param name="code">The question code, for example <c>Q_AUTO_USAGE</c>.</param>
    public string Question(string code) => Read(Labels, $"question.{code}");

    /// <summary>
    /// The wording of the part of the policy a finding is about: a question, a coverage, or the code itself
    /// when the finding names something the vocabulary of the lines does not translate — a count, a field.
    /// </summary>
    /// <param name="subject">The subject of a finding.</param>
    public string Subject(string subject)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(subject);

        return Labels.GetString($"question.{subject}", _localization.Culture)
            ?? Labels.GetString($"coverage.{subject}", _localization.Culture)
            ?? subject;
    }

    /// <summary>The name of a rating factor.</summary>
    /// <param name="code">The factor code, for example <c>AUTO_TERRITORY</c>.</param>
    public string Factor(string code) => Read(Labels, $"factor.{code}");

    /// <summary>The name of a lifecycle status of a policy.</summary>
    /// <param name="status">The status.</param>
    public string Status(PolicyStatus status) => Read(Chrome, status switch
    {
        PolicyStatus.Quote => "status.QUOTE",
        PolicyStatus.Bound => "status.BOUND",
        PolicyStatus.Issued => "status.ISSUED",
        _ => "status.CANCELLED",
    });

    /// <summary>How a policy reads on the day it is shown: in force, not yet effective, ended, cancelled.</summary>
    /// <param name="reading">The reading of the day.</param>
    public string Reading(PolicyReading reading) => Read(Chrome, reading switch
    {
        PolicyReading.NotYetEffective => "reading.NOT_YET_EFFECTIVE",
        PolicyReading.InForce => "reading.IN_FORCE",
        PolicyReading.TermEnded => "reading.TERM_ENDED",
        _ => "reading.CANCELLED",
    });

    /// <summary>The name of a kind of journal entry.</summary>
    /// <param name="type">The kind of entry.</param>
    public string TransactionType(PolicyTransactionType type) => Read(Chrome, type switch
    {
        PolicyTransactionType.NewBusiness => "transaction.NEW_BUSINESS",
        PolicyTransactionType.Endorsement => "transaction.ENDORSEMENT",
        _ => "transaction.CANCELLATION",
    });

    /// <summary>The name of a kind of change an endorsement makes.</summary>
    /// <param name="changeType">The kind of change.</param>
    public string ChangeType(EndorsementChangeType changeType) => Read(Chrome, changeType switch
    {
        EndorsementChangeType.Coverage => "endorsement.type.COVERAGE",
        EndorsementChangeType.Limit => "endorsement.type.LIMIT",
        EndorsementChangeType.Deductible => "endorsement.type.DEDUCTIBLE",
        EndorsementChangeType.Driver => "endorsement.type.DRIVER",
        _ => "endorsement.type.INSURED_OBJECT",
    });

    /// <summary>The name of the reason an endorsement or a cancellation records.</summary>
    /// <param name="reason">The reason.</param>
    public string ChangeReason(PolicyChangeReason reason) => Read(Chrome, reason switch
    {
        PolicyChangeReason.InsuredRequest => "reason.INSURED_REQUEST",
        PolicyChangeReason.DataCorrection => "reason.DATA_CORRECTION",
        PolicyChangeReason.Underwriter => "reason.UNDERWRITER",
        _ => "reason.OTHER",
    });

    /// <summary>The text of an option or a band of the catalog.</summary>
    /// <param name="key">The key the catalog publishes, for example <c>RIGA_CENTER</c>.</param>
    public string Key(string key) => Read(Labels, $"key.{key}");

    /// <summary>The text of an error code: the sentence the reader sees, never the message of the failure.</summary>
    /// <param name="code">The stable code of the failure.</param>
    public string Error(ErrorCode code)
    {
        ArgumentNullException.ThrowIfNull(code);

        string? text = Chrome.GetString($"error.{code.Value}", _localization.Culture);
        return text ?? string.Format(
            _localization.Culture,
            Read(Chrome, "error.fallback"),
            code.Value);
    }

    /// <summary>The text of an error.</summary>
    /// <param name="error">The failure.</param>
    public string Error(Error error)
    {
        ArgumentNullException.ThrowIfNull(error);

        return Error(error.Code);
    }

    /// <summary>An amount in the currency of the policy.</summary>
    /// <param name="amount">The amount.</param>
    /// <param name="currency">The ISO 4217 code of the currency.</param>
    public string Money(decimal amount, string currency) =>
        string.Concat(amount.ToString("N2", _localization.Culture), " ", currency);

    /// <summary>A number without decimals, for a count.</summary>
    /// <param name="value">The number.</param>
    public string Count(decimal value) => value.ToString("N0", _localization.Culture);

    /// <summary>A date as the language writes it.</summary>
    /// <param name="value">The day.</param>
    public string Date(DateOnly value) => value.ToString("d", _localization.Culture);

    /// <summary>A moment as the language writes it.</summary>
    /// <param name="value">The moment.</param>
    public string Moment(DateTimeOffset value) => value.ToLocalTime().ToString("g", _localization.Culture);

    /// <summary>Reads a key of a resource set, and fails when the key is missing.</summary>
    private string Read(ResourceManager resources, string key) =>
        resources.GetString(key, _localization.Culture)
        ?? throw new InvalidOperationException(
            $"The resource key '{key}' is missing from {resources.BaseName}.resx.");
}
