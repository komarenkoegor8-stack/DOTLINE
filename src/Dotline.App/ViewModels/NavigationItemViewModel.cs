namespace Dotline.App.ViewModels;

public sealed class NavigationItemViewModel(string number, string label, string description) : ObservableObject
{
    private bool isSelected;

    public string Number { get; } = number;
    public string Label { get; } = label;
    public string Description { get; } = description;

    public bool IsSelected
    {
        get => isSelected;
        set => SetProperty(ref isSelected, value);
    }
}
