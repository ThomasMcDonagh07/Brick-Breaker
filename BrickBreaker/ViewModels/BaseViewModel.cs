using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace BrickBreaker.ViewModels;

/// <summary>
/// Implements INotifyPropertyChanged so XAML bindings update when a property changes.
/// (I wrote this myself because the MAUI Community Toolkit isn't allowed.)
/// </summary>
public abstract class BaseViewModel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>[CallerMemberName] fills in the property name automatically.</summary>
    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    /// <summary>
    /// Sets the field and raises PropertyChanged - but only if the value really changed.
    /// This matters on the game HUD, which is updated 60 times a second.
    /// </summary>
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}
