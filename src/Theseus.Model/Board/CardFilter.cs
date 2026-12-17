namespace Theseus.Model.Board;

/// <summary>
/// The one filter the board, the project view and the project tabs ask what to show. The tags are those ticked in the
/// Tags list and those typed with <c>#</c>, matched the one way the Any | All toggle says.
/// </summary>
/// <param name="Query">What is typed in the box.</param>
/// <param name="TickedTags">The tags ticked in the Tags list.</param>
/// <param name="Match">Any or All, for the tags.</param>
public sealed record CardFilter(SearchQuery Query, IReadOnlyList<string> TickedTags, TagMatch Match)
{
    /// <summary>No search and no tags: the board as it is.</summary>
    public static CardFilter None { get; } = new(SearchQuery.Empty, [], TagMatch.Any);

    public WorkedOn WorkedOn { get; init; } = WorkedOn.AnyTime;

    public bool ActiveOnly { get; init; }

    public bool HideRest { get; init; }

    /// <summary>The tags filtered by, ticked or typed, each once.</summary>
    public IReadOnlyList<string> Tags => [.. TickedTags.Concat(Query.Tags).Distinct(StringComparer.Ordinal)];

    /// <summary>Whether words, tags or Worked on narrow the board; Active only and Hide the rest narrow nothing by themselves.</summary>
    public bool IsOn => Query.Words.Count > 0 || Tags.Count > 0 || WorkedOn.Narrows;

    public bool HidesWhatDoesNotMatch => HideRest && IsOn;

    public bool HidesAnything => HidesWhatDoesNotMatch || ActiveOnly;

    /// <summary>Whether a row or column it leaves with no card goes too.</summary>
    public bool HidesEmptyPlaces => HideRest && (IsOn || ActiveOnly);

    /// <summary>Whether the card's tags satisfy the tags filtered by. No tags admits every card.</summary>
    public bool AdmitsTags(IReadOnlyList<string> cardTags)
    {
        ArgumentNullException.ThrowIfNull(cardTags);
        IReadOnlyList<string> tags = Tags;

        if (tags.Count == 0)
        {
            return true;
        }

        return Match == TagMatch.All
            ? tags.All(tag => cardTags.Contains(tag, StringComparer.Ordinal))
            : tags.Any(tag => cardTags.Contains(tag, StringComparer.Ordinal));
    }

    /// <summary>Whether the card shows: it matches the words, and its tags satisfy the tag filter.</summary>
    public bool Admits(SearchableCard card)
    {
        ArgumentNullException.ThrowIfNull(card);

        return AdmitsTags(card.Tags) && CardSearch.Matches(Query.Words, card);
    }

    public bool Admits(FilterableCard card)
    {
        ArgumentNullException.ThrowIfNull(card);

        return Admits(card.Text) && WorkedOn.Admits(card.SinceWorkedOn);
    }

    /// <summary>Whether a project matches: by its own card, or by any card in it.</summary>
    public bool Admits(FilterableProject project)
    {
        ArgumentNullException.ThrowIfNull(project);

        return Admits(project.AsOneCard) || project.Cards.Any(Admits);
    }

    public CardShowing Showing(FilterableCard card)
    {
        ArgumentNullException.ThrowIfNull(card);

        return Showing(Admits(card), card.IsActive);
    }

    public CardShowing Showing(FilterableProject project)
    {
        ArgumentNullException.ThrowIfNull(project);

        return Showing(Admits(project), project.IsActive);
    }

    /// <summary>How a project's tab shows: by the tags on the project's own card alone. The open tab is never hidden.</summary>
    public CardShowing ShowingTab(FilterableProject project, bool isOpen)
    {
        ArgumentNullException.ThrowIfNull(project);

        CardShowing showing = Showing(AdmitsTags(project.Own.Text.Tags) && WithoutTags.Admits(project), project.IsActive);

        return isOpen && showing == CardShowing.Hidden ? CardShowing.Dimmed : showing;
    }

    public bool Equals(CardFilter? other) => other is not null
        && Query.Words.SequenceEqual(other.Query.Words, StringComparer.Ordinal)
        && Tags.SequenceEqual(other.Tags, StringComparer.Ordinal)
        && (Match, WorkedOn, ActiveOnly, HideRest) == (other.Match, other.WorkedOn, other.ActiveOnly, other.HideRest);

    public override int GetHashCode() => HashCode.Combine(Query.Words.Count, Tags.Count, Match, WorkedOn, ActiveOnly, HideRest);

    /// <summary>
    /// What the board's title line says while it filters: "Filtered: #bym · 'search' · 3 of 112"; empty when
    /// nothing filters. Several tags are joined by "or" under Any and "+" under All.
    /// </summary>
    public string Describe(int matching, int total)
    {
        if (!IsOn)
        {
            return string.Empty;
        }

        List<string> parts = new List<string>();
        IReadOnlyList<string> tags = Tags;

        if (tags.Count > 0)
        {
            parts.Add(string.Join(Match == TagMatch.All ? " + " : " or ", tags.Select(tag => "#" + tag)));
        }

        if (Query.Words.Count > 0)
        {
            parts.Add($"'{string.Join(' ', Query.Words)}'");
        }

        if (WorkedOn.Narrows)
        {
            parts.Add(WorkedOn.ToString());
        }

        parts.Add($"{matching} of {total}");

        return "Filtered: " + string.Join(" · ", parts);
    }

    private CardFilter WithoutTags => this with { TickedTags = [], Query = Query with { Tags = [] } };

    private CardShowing Showing(bool matches, bool active) =>
        (ActiveOnly && !active) || (HidesWhatDoesNotMatch && !matches) ? CardShowing.Hidden
        : IsOn && !matches ? CardShowing.Dimmed
        : CardShowing.Shown;
}
