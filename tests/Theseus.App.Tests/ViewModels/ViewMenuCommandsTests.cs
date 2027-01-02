using System.ComponentModel;
using Theseus.App.ViewModels;
using Theseus.ViewModels.Primitives;

namespace Theseus.Tests.ViewModels;

/// <summary>
/// The View menu's Fold all and Unfold all act on what is shown, the board's cards or the open project's pieces of work,
/// and the side panels' commands are greyed with their reason while the panel cannot act.
/// </summary>
[TestFixture]
public class ViewMenuCommandsTests
{
    private bool _onBoard = true;
    private int _folded;
    private ViewMenuCommands _menu = null!;

    [SetUp]
    public void SetUp()
    {
        _onBoard = true;
        _folded = 0;
        _menu = new ViewMenuCommands(new CommandSet(), new Owner(), () => _onBoard,
            (new Command(_ => _folded++), new Command(_ => { }, _ => false), new Command(_ => { })), () => null, () => null, () => null, () => null);
    }

    [Test]
    public void OnTheBoard_FoldAll_FoldsTheBoardsCards()
    {
        _menu.FoldAll.Execute(null);

        Assert.That(_folded, Is.EqualTo(1));
    }

    [Test]
    public void OnTheBoard_WithNothingFolded_UnfoldAllSaysSo()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_menu.UnfoldAll.CanExecute(null), Is.False);
            Assert.That(_menu.UnfoldAll.WhyNot, Is.EqualTo("No card is folded"));
        });
    }

    [Test]
    public void WithNothingShownToFold_FoldAllSaysSo()
    {
        _onBoard = false;

        Assert.Multiple(() =>
        {
            Assert.That(_menu.FoldAll.CanExecute(null), Is.False);
            Assert.That(_menu.FoldAll.WhyNot, Is.EqualTo("Nothing is there to fold or unfold"));
        });
    }

    [Test]
    public void WithNoPanels_TheirCommandsSayWhy()
    {
        Assert.Multiple(() =>
        {
            Assert.That(_menu.FoldChains.CanExecute(null), Is.False);
            Assert.That(_menu.FoldChains.WhyNot, Is.EqualTo("There are no chains to fold"));
            Assert.That(_menu.AddLink.CanExecute(null), Is.False);
            Assert.That(_menu.AddLink.WhyNot, Is.EqualTo("Show a card's chain in the Chains panel first"));
            Assert.That(_menu.UnfoldLocks.CanExecute(null), Is.False);
        });
    }

    private sealed class Owner : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged
        {
            add { }
            remove { }
        }
    }
}
