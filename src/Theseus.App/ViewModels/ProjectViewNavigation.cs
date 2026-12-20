using System.Text.RegularExpressions;
using Theseus.Model.Board;
using Theseus.Model.Projects;
using Theseus.Model.Questions;

namespace Theseus.App.ViewModels;

/// <summary>Moving around a project view: following links, selecting, and going back to a place from the history.</summary>
internal sealed class ProjectViewNavigation
{
    // A place's selection naming a card rather than a box, for a link followed from another project.
    private const string CardPlace = "card:";

    private readonly ProjectViewModel _view;
    private readonly ProjectViewPosition _position;
    private readonly ProjectViewFolds _folds;
    private readonly ProjectViewFilter _filter;

    public ProjectViewNavigation(ProjectViewModel view, ProjectViewPosition position, ProjectViewFolds folds, ProjectViewFilter filter)
    {
        _view = view;
        _position = position;
        _folds = folds;
        _filter = filter;
    }

    /// <summary>Follows a link to an objective: highlights it and selects its heading or first box. A jump.</summary>
    public void GoToObjective(string number)
    {
        _view.ShowWork();
        _filter.Highlight(number);

        if (_view.IsGroupedByObjectives && _view.AllObjectives.FirstOrDefault(objective => objective.Objective?.Number == number) is { } heading)
        {
            // A filter that hides the heading gives way, or the selection would be nowhere on screen.
            if (!heading.IsShown)
            {
                _filter.Clear();
            }

            Select(heading, reveal: true);
        }
        else if (_view.AllNodes.FirstOrDefault(node => node.Piece.ObjectiveNumber == number) is { } first)
        {
            _folds.Reveal(first);
            Select(first, reveal: true);
        }

        _view.Actions.Jumped($"objective:{number}");
    }

    /// <summary>Where a token in a sentence leads: an objective, or the first piece whose workstream carries the code; null for none.</summary>
    public (Action Follow, string ToolTip)? LinkTarget(string token)
    {
        if (token.StartsWith("Objective ", StringComparison.OrdinalIgnoreCase))
        {
            string number = token[(token.IndexOf(' ', StringComparison.Ordinal) + 1)..];

            return _view.AllObjectives.Any(heading => heading.Objective?.Number == number)
                ? (() => GoToObjective(number), $"Go to objective {number}")
                : null;
        }

        Regex code = new Regex($@"\b{Regex.Escape(token)}\b");

        return _view.AllNodes.Where(node => code.IsMatch(node.Workstream)).OrderByDescending(node => node.Piece.IsCurrentPiece).FirstOrDefault() is { } piece
            ? (() => GoToPiece(piece.Name), $"Go to {piece.Title}")
            : null;
    }

    /// <summary>Where a card code in a session's question leads: its card in the asking card's project; null for none.</summary>
    public (Action Follow, string ToolTip)? QuestionLinkTarget(QuestionCardCodes codes, string token)
    {
        if (codes.Named(token) is not { } card)
        {
            return null;
        }

        string tip = $"{card.Title}, in {codes.Asker.ProjectTitle}";

        if (string.Equals(codes.Asker.Project, _view.Name, StringComparison.OrdinalIgnoreCase))
        {
            return (() => GoToCard(card.Key), tip);
        }

        return (() => _view.Actions.GoToPlace(new ViewPlace(codes.Asker.Project, null, CardPlace + card.Key)), tip);
    }

    /// <summary>Follows a link to a card: selects and shows its box, or opens the card when it works none here.</summary>
    public void GoToCard(string key)
    {
        if (RevealCard(key) is { } node)
        {
            _view.Actions.Jumped(node.Name);
        }
    }

    /// <summary>Follows a link to a piece: opens what hides it, selects it, and records the jump.</summary>
    public void GoToPiece(string name)
    {
        if (_view.AllNodes.FirstOrDefault(node => node.Name == name) is { } node)
        {
            Show(node);
            _view.Actions.Jumped(name);
        }
    }

    /// <summary>Puts the view back at a place from the history: its lens and what was selected. Not a jump.</summary>
    public void GoTo(string? lens, string? selection)
    {
        if (lens is not null && Enum.TryParse(lens, out Theseus.Model.Settings.ProjectViewGrouping grouping))
        {
            _view.Choose(true, grouping);
        }

        if (selection is null)
        {
            Select(null, reveal: true);
            _filter.Highlight(null);
        }
        else if (selection.StartsWith("objective:", StringComparison.Ordinal))
        {
            string number = selection["objective:".Length..];
            _filter.Highlight(number);
            Select(_view.IsGroupedByObjectives && _view.AllObjectives.FirstOrDefault(objective => objective.Objective?.Number == number) is { } heading
                ? heading
                : _view.AllNodes.FirstOrDefault(node => node.Piece.ObjectiveNumber == number), reveal: true);
        }
        else if (selection.StartsWith(CardPlace, StringComparison.Ordinal))
        {
            RevealCard(selection[CardPlace.Length..]);
        }
        else if (_view.AllNodes.FirstOrDefault(node => node.Name == selection) is { } node)
        {
            _folds.Reveal(node);
            Select(node, reveal: true);
        }
    }

    /// <summary>Opens what hides the search's matching boxes, as following a link does.</summary>
    public void RevealSearch()
    {
        if (_position.SearchHits.Count > 0)
        {
            _view.ShowWork();
        }

        foreach (PieceNodeViewModel node in _position.SearchHits)
        {
            _folds.Reveal(node);
        }
    }

    /// <summary>The box selected, or the box of the stage selected; null for neither.</summary>
    public PieceNodeViewModel? SelectedBox => _position.Selection as PieceNodeViewModel ?? (_position.Selection as StageNodeViewModel)?.Piece;

    /// <summary>Whether the box selected is one the search finds.</summary>
    public bool IsOnASearchHit => SelectedBox is { } selected && _position.SearchHits.Contains(selected);

    /// <summary>Selects and scrolls to the next or previous box the search finds and the board's filter shows, wrapping at either end.</summary>
    public void StepSearch(bool forward)
    {
        List<PieceNodeViewModel> hits = [.. _view.AllNodes.Where(node => _position.SearchHits.Contains(node) && !_filter.IsHiddenByBoard(node))];

        if (MatchCursor.Step(hits.Count, SelectedBox is { } selected ? hits.IndexOf(selected) : -1, forward) is var next and >= 0)
        {
            Show(hits[next]);
        }
    }

    /// <summary>The owner's own press on a stage opens its box, remembered like any other toggle, and selects the stage.</summary>
    public void Reveal(StageNodeViewModel stage)
    {
        if (!stage.Piece.IsOpen)
        {
            _folds.Toggle(stage.Piece);
        }

        Select(stage, reveal: true);
    }

    /// <summary>
    /// Selects a box, a stage, a heading, or nothing. A refresh restores the selection without revealing it: a selected
    /// piece that finished moves under the folded done heading, and opening that by itself would be remembered.
    /// </summary>
    public void Select(object? item, bool reveal)
    {
        object? before = _position.Selection;
        SetSelected(before, false);
        _position.Selection = Find(item);

        if (reveal && _position.Selection is not null)
        {
            _view.ShowWork();
        }

        // A box he selects is never hidden under a folded heading of its state.
        if (reveal && SelectedBox is { } box
            && _view.WorkGroups.FirstOrDefault(group => !group.IsOpen && group.Boxes.Contains(box)) is { } folded)
        {
            _folds.Toggle(folded);
        }

        SetSelected(_position.Selection, true);
        _view.Selected(_position.Selection);

        if (!ReferenceEquals(before, _position.Selection))
        {
            _view.Actions.SelectionMoved();
        }
    }

    /// <summary>Esc: closes the overlay, else clears the filter when nothing is selected, else the selection.</summary>
    public void Escape()
    {
        if (_view.IsOverlayOpen)
        {
            _view.SetOverlay(false);
        }
        else if (_position.Selection is null && _position.Filter.Count > 0)
        {
            _filter.Clear();
        }
        else
        {
            Select(null, reveal: true);
        }
    }

    /// <summary>What is on screen now for an item, which may have been made by an earlier reading; null when it is gone.</summary>
    public object? Find(object? item) => item switch
    {
        PieceNodeViewModel piece => _view.AllNodes.FirstOrDefault(node => ReferenceEquals(node, piece))
                                    ?? _view.AllNodes.FirstOrDefault(node => node.Name == piece.Name),
        StageNodeViewModel stage => _view.AllNodes.FirstOrDefault(node => node.Name == stage.Piece.Name)?.Stages
            .FirstOrDefault(each => each.Name == stage.Name),
        PhaseHeadingViewModel phase => _view.Phases.FirstOrDefault(each => each.Number == phase.Number),
        ObjectiveHeadingViewModel objective => _view.AllObjectives.FirstOrDefault(each => each.Number == objective.Number),
        _ => null,
    };

    /// <summary>The box a card works now, else one it worked, else the box of the step it checks; null when it has none here.</summary>
    public PieceNodeViewModel? BoxOf(string key) =>
        _view.AllNodes.Where(node => string.Equals(node.Piece.CardKey, key, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(node => node.Piece.IsCurrentPiece).FirstOrDefault()
        ?? _view.AllNodes.FirstOrDefault(node => node.Piece.CheckCards.Any(check => string.Equals(check.Key, key, StringComparison.OrdinalIgnoreCase)));

    // Selected, with nothing folded or filtered over it, and scrolled to.
    private void Show(PieceNodeViewModel node)
    {
        if (!node.IsShown)
        {
            _filter.Clear();
        }

        _folds.Reveal(node);
        Select(node, reveal: true);
        _view.ScrollTo(node);
    }

    // A card's box selected and shown, or the card opened elsewhere when it has none here.
    private PieceNodeViewModel? RevealCard(string key)
    {
        if (BoxOf(key) is { } node)
        {
            Show(node);

            return node;
        }

        _view.Actions.OpenCard(key);

        return null;
    }

    private static void SetSelected(object? item, bool selected)
    {
        switch (item)
        {
            case PieceNodeViewModel piece:
                piece.IsSelected = selected;
                break;
            case StageNodeViewModel stage:
                stage.IsSelected = selected;
                stage.Piece.IsSelected = selected;
                break;
            case PhaseHeadingViewModel phase:
                phase.IsSelected = selected;
                break;
            case ObjectiveHeadingViewModel objective:
                objective.IsSelected = selected;
                break;
        }
    }
}
