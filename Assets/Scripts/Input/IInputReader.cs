using System;
using UnityEngine;

namespace Heartforge.Input
{
    public interface IInputReader
    {
        Vector2 Move { get; }

        Vector2 Aim { get; }

        bool IsPrimaryFireHeld { get; }

        bool IsInteractHeld { get; }

        bool IsUsingGamepad { get; }

        event Action<Vector2> NavigatePerformed;

        event Action ConfirmPressed;

        event Action CancelPressed;

        event Action InteractPressed;

        event Action PausePressed;

        // I / the gamepad's View button: the loadout panel between waves, the player view over the
        // card reward and the shop (playtest 2026-11-17, Q15).
        event Action LoadoutPressed;

        event Action PreviousPressed;

        event Action NextPressed;

        event Action PreviousTowerTypePressed;

        event Action NextTowerTypePressed;

        void ApplyContext(InputContextData context);

        void ResetInputState();
    }
}