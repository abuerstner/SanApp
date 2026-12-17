namespace SanApp.Web.State;

public sealed class VehicleChangeNotifier
{
    public event Action? Changed;

    public void NotifyChanged() => Changed?.Invoke();
}