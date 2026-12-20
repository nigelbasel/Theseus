namespace Theseus.App.ViewModels;

/// <summary>A ruling on a resource, made by the arbiter or by the owner, with the owner's overturn.</summary>
public sealed class LockRulingViewModel : ObservableObject
{
    private bool _isUnderWay;

    public LockRulingViewModel(string name, string text, Action<string> overturn)
    {
        Name = name;
        Text = text;
        OverturnCommand = new Command(_ => overturn(Name), _ => !IsUnderWay, this);
    }

    public string Name { get; }

    public string Text { get; }

    /// <summary>Whether what was pressed on it is still being done.</summary>
    public bool IsUnderWay
    {
        get => _isUnderWay;
        set => Set(ref _isUnderWay, value);
    }

    public Command OverturnCommand { get; }
}
