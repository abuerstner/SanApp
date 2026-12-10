namespace SanApp.Web.State;

public sealed class UserAccessState
{
    public Guid? SelectedProgramUserId { get; private set; }

    public event Action? Changed;

    public void SelectProgramUser(Guid? programUserId)
    {
        if (SelectedProgramUserId == programUserId)
        {
            return;
        }

        SelectedProgramUserId = programUserId;
        Changed?.Invoke();
    }
}
