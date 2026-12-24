using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace MachineWidget.App;

public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? property = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
        return true;
    }

    /// <summary>Replaces a list only when its items differ, so the view keeps its rows and the keyboard its place.</summary>
    protected void SetList<T>(ref IReadOnlyList<T> field, IReadOnlyList<T> value, [CallerMemberName] string? property = null)
    {
        if (!field.SequenceEqual(value)) Set(ref field, value, property);
    }
}

public sealed class Command(Action run) : ICommand
{
    // Commands here are always available, so there is nothing to announce.
    public event EventHandler? CanExecuteChanged { add { } remove { } }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter) => run();
}

public sealed class Command<T>(Action<T> run) : ICommand
{
    public event EventHandler? CanExecuteChanged { add { } remove { } }

    public bool CanExecute(object? parameter) => true;

    public void Execute(object? parameter) => run((T)parameter!);
}
