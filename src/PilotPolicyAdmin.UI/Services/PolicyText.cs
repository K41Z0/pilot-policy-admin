using PilotPolicyAdmin.Domain.Lines;
using PilotPolicyAdmin.Domain.Policies;

namespace PilotPolicyAdmin.UI.Services;

/// <summary>
/// The text of the values of the catalog and of the policy: limits, deductibles and answers
/// (ARCHITECTURE.md §4.12 — formatting is the arithmetic a component may do, and it is done once, here).
/// </summary>
/// <remarks>
/// The catalog publishes keys and amounts, not sentences: a limit set is a list of scopes and amounts, and
/// the words that say «per person» or «in the aggregate» are resources. Composing them here keeps every card
/// and every summary consistent, and keeps a component from inventing a currency format.
/// </remarks>
public sealed class PolicyText
{
    private readonly UiText _text;

    /// <summary>Creates the formatter.</summary>
    /// <param name="text">The reader of the resources.</param>
    /// <exception cref="ArgumentNullException">The reader is null.</exception>
    public PolicyText(UiText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        _text = text;
    }

    /// <summary>The text of a limit set: its scope and amount per entry, or its derivation.</summary>
    /// <param name="set">The limit set.</param>
    /// <param name="currency">The currency of the policy.</param>
    public string LimitSet(LimitSet set, string currency)
    {
        ArgumentNullException.ThrowIfNull(set);

        return string.Join(
            _text["value.separator"],
            set.Limits.Select(entry => entry.DerivedFrom is { } derivation
                ? _text.Format("value.percentOf", derivation.Percent, _text.Coverage(derivation.CoverageCode))
                : entry.Scope == LimitScope.SumInsured
                    ? _text["value.sumInsured"]
                    : Compose(entry.Scope, entry.Amount, currency)));
    }

    /// <summary>The text of a resolved limit of the policy.</summary>
    /// <param name="limit">The limit.</param>
    /// <param name="currency">The currency of the policy.</param>
    public string Limit(Limit limit, string currency)
    {
        ArgumentNullException.ThrowIfNull(limit);

        if (limit.DerivedFrom is { } derivation)
        {
            return _text.Format(
                "value.percentOf",
                derivation.Percent,
                _text.Coverage(derivation.CoverageCode));
        }

        return Compose(limit.Scope, limit.Amount, currency);
    }

    /// <summary>The text of an option of a deductible.</summary>
    /// <param name="option">The option.</param>
    /// <param name="currency">The currency of the policy.</param>
    public string DeductibleOption(DeductibleOption option, string currency)
    {
        ArgumentNullException.ThrowIfNull(option);

        return Deductible(option.Type, option.Amount, option.Basis, currency);
    }

    /// <summary>The text of a deductible of the policy.</summary>
    /// <param name="deductible">The deductible.</param>
    /// <param name="currency">The currency of the policy.</param>
    public string Deductible(Deductible deductible, string currency)
    {
        ArgumentNullException.ThrowIfNull(deductible);

        return Deductible(deductible.Type, deductible.Amount, deductible.Basis, currency);
    }

    /// <summary>The text of an answer, in the words of the reader.</summary>
    /// <param name="answer">The answer.</param>
    /// <param name="draft">The draft the answer belongs to, for the name of a party.</param>
    public string Answer(UnderwritingAnswer answer, Policy draft)
    {
        ArgumentNullException.ThrowIfNull(answer);
        ArgumentNullException.ThrowIfNull(draft);

        return answer.Value switch
        {
            TextValue choice => _text.Key(choice.Value),
            BooleanValue boolean => boolean.Value ? _text["question.yes"] : _text["question.no"],
            NumberValue number => _text.Count(number.Value),
            DateValue date => _text.Date(date.Value),
            DateRangeValue range => $"{_text.Date(range.From)} – {_text.Date(range.To)}",
            PartyReferenceValue reference => draft.FindParty(reference.PartyId)?.FullName ?? _text["value.notSet"],
            PartyListValue list => string.Join(
                _text["value.separator"],
                list.PartyIds.Select(partyId => draft.FindParty(partyId)?.FullName).OfType<string>()),
            TextListValue list => string.Join(_text["value.separator"], list.Values),
            _ => _text["value.notSet"],
        };
    }

    /// <summary>The text of the answer to a question, or the fact that there is none.</summary>
    /// <param name="answer">The answer, if one was given.</param>
    /// <param name="draft">The draft the answer belongs to.</param>
    public string AnswerOf(UnderwritingAnswer? answer, Policy draft) =>
        answer is null ? _text["question.notAnswered"] : Answer(answer, draft);

    /// <summary>A limit of a scope with its amount.</summary>
    private string Compose(LimitScope scope, decimal amount, string currency) =>
        string.Concat(ScopeKey(scope), ": ", _text.Money(amount, currency));

    /// <summary>The text of a deductible of a type, an amount and a basis.</summary>
    private string Deductible(DeductibleType type, decimal amount, DeductibleBasis basis, string currency)
    {
        string amountText = type switch
        {
            DeductibleType.Fixed => _text.Money(amount, currency),
            DeductibleType.Percent => _text.Format("value.percentOf", amount, _text["value.sumInsured"]),
            _ => _text.Format("value.days", _text.Count(amount)),
        };

        string typeText = type switch
        {
            DeductibleType.Fixed => _text["value.fixed"],
            DeductibleType.Percent => _text["value.percent"],
            _ => _text["value.waitingDays"],
        };

        string basisText = basis == DeductibleBasis.PerEvent ? _text["value.perEvent"] : _text["value.perClaim"];

        return string.Concat(typeText, ": ", amountText, ", ", basisText);
    }

    /// <summary>The word of a limit scope.</summary>
    private string ScopeKey(LimitScope scope) => scope switch
    {
        LimitScope.PerPerson => _text["value.perPerson"],
        LimitScope.PerAccident => _text["value.perAccident"],
        LimitScope.PerOccurrence => _text["value.perOccurrence"],
        LimitScope.Aggregate => _text["value.aggregate"],
        LimitScope.PerDay => _text["value.perDay"],
        LimitScope.PerItem => _text["value.perItem"],
        _ => _text["value.sumInsured"],
    };
}
