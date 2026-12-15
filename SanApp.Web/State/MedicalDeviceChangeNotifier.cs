namespace SanApp.Web.State;

public sealed class MedicalDeviceChangeNotifier
{
    public event Action? Changed;

    public void NotifyChanged() => Changed?.Invoke();
}