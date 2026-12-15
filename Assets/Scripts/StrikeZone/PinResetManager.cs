using UnityEngine;

public sealed class PinResetManager : MonoBehaviour
{
    [SerializeField] BowlingPin[] pins;

    public BowlingPin[] Pins => pins;
    public int PinCount => pins != null ? pins.Length : 0;
    public int StandingPinCount
    {
        get
        {
            int count = 0;
            if (pins == null)
                return count;

            foreach (BowlingPin pin in pins)
                if (pin != null && pin.gameObject.activeSelf && !pin.HasFallen)
                    count++;
            return count;
        }
    }
    public int FallenPinCount
    {
        get
        {
            int count = 0;
            if (pins == null)
                return count;

            foreach (BowlingPin pin in pins)
                if (pin != null && pin.gameObject.activeSelf && pin.HasFallen)
                    count++;
            return count;
        }
    }

    public bool AreAllPinsSettled
    {
        get
        {
            if (pins == null)
                return false;

            foreach (BowlingPin pin in pins)
                if (pin != null && pin.gameObject.activeSelf && !pin.IsSettled)
                    return false;
            return true;
        }
    }

    public void SetPins(BowlingPin[] pinInstances)
    {
        pins = pinInstances;
    }

    public void ResetAllPins()
    {
        if (pins == null)
            return;

        foreach (BowlingPin pin in pins)
            if (pin != null)
                pin.ResetPin();
    }

    public void PrepareForNextRoll(bool resetRack)
    {
        if (resetRack)
        {
            ResetAllPins();
            return;
        }

        HideFallenPins();
    }

    public void HideFallenPins()
    {
        if (pins == null)
            return;

        foreach (BowlingPin pin in pins)
            if (pin != null && pin.gameObject.activeSelf)
                pin.HideAfterRoll();
    }
}
