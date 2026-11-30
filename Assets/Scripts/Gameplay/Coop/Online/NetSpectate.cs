using System.Collections.Generic;
using Heartforge.Gameplay.Combat;
using Heartforge.Input;
using Heartforge.UI;
using Heartforge.UI.Cards;
using UnityEngine;

namespace Heartforge.Gameplay.Coop.Online
{
    // Owner, 2026-11-24: online, a fallen player watches a living teammate until the wave is beaten
    // (every fallen player stands up at 10 %) or everyone is down. Previous / Next switch between the
    // living teammates. Local co-op needs none of this: its players share one screen.
    public sealed class NetSpectate : MonoBehaviour
    {
        private static NetSpectate s_instance;
        private readonly List<NetAvatar> _living = new List<NetAvatar>();
        private NetAvatar _watched;
        private IInputReader _reader;

        // The teammate the camera follows (CameraFollowController); null while this player stands.
        public static Transform Watching => s_instance != null && s_instance._watched != null ? s_instance._watched.transform : null;

        // "Watching P1 Name", for NetChat's banner; null while this player stands.
        public static string Label
        {
            get
            {
                if (s_instance == null || s_instance._watched == null)
                {
                    return null;
                }

                var line = LocalizationService.Resolve("Watching ", "Du schaust zu: ") + s_instance._watched.DisplayNameOrSeat();
                return s_instance._living.Count < 2 ? line
                    : line + "   " + CardScreenGlyphs.Key(s_instance._reader, "UI", "Previous", "LB", "Q") + " / "
                        + CardScreenGlyphs.Key(s_instance._reader, "UI", "Next", "RB", "E") + LocalizationService.Resolve(" switch", " wechseln");
            }
        }

        private void Awake()
        {
            s_instance = this;
        }

        private void OnDestroy()
        {
            Unbind();

            if (s_instance == this)
            {
                s_instance = null;
            }
        }

        private void Update()
        {
            var player = PlayerCombatController.Primary;
            _living.Clear();

            if (NetSession.IsRunning && player != null && !player.IsAlive)
            {
                foreach (var avatar in NetAvatar.All)
                {
                    if (avatar != null && !avatar.IsOwner && avatar.InRun && avatar.IsAlive)
                    {
                        _living.Add(avatar);
                    }
                }

                _living.Sort((a, b) => a.Seat.CompareTo(b.Seat));
            }

            if (_living.Count == 0)
            {
                _watched = null;
                Unbind();
                return;
            }

            if (_watched == null || !_living.Contains(_watched))
            {
                _watched = _living[0];
            }

            if (_reader == null && player.Input != null)
            {
                _reader = player.Input;
                _reader.PreviousPressed += WatchPrevious;
                _reader.NextPressed += WatchNext;
            }
        }

        private void WatchPrevious() => Step(-1);

        private void WatchNext() => Step(1);

        private void Step(int direction)
        {
            if (_living.Count < 2)
            {
                return;
            }

            var index = Mathf.Max(0, _living.IndexOf(_watched));
            _watched = _living[(index + direction + _living.Count) % _living.Count];
        }

        private void Unbind()
        {
            if (_reader == null)
            {
                return;
            }

            _reader.PreviousPressed -= WatchPrevious;
            _reader.NextPressed -= WatchNext;
            _reader = null;
        }
    }
}
