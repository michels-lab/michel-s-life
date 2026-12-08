namespace MichelsLife;

// Fail closed on unrelated, repeated or out-of-phase dialogs. The two
// exact copies are the canonical English and Spanish onboarding messages.
internal sealed class NativeOnboardingConfirmation
{
    private bool _armed;
    internal bool Confirmed { get; private set; }
    internal bool Unexpected { get; private set; }

    internal void Arm()
    {
        if (_armed || Confirmed || Unexpected) throw new InvalidOperationException("Onboarding confirmation already used or invalid");
        _armed = true;
    }

    internal void Disarm() => _armed = false;

    internal bool Observe(bool isConfirm, string? message)
    {
        if (_armed && !Confirmed && !Unexpected && isConfirm &&
            (message == "Start with an empty board? You can create missions and contracts later." ||
             message == "¿Empezar con un tablero vacío? Puedes crear misiones y contratos después."))
        {
            Confirmed = true;
            return true;
        }
        Unexpected = true;
        return false;
    }
}
