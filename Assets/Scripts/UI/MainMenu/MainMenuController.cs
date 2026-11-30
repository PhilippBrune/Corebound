using System;
using System.Collections.Generic;
using UnityEngine;

namespace Heartforge.UI.MainMenu
{
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] private MainMenuFlowData _flowData;
        [SerializeField] private UnityEngine.Object _stateProviderSource;
        [SerializeField] private MainMenuState _fallbackState = new MainMenuState(false, false, false);

        private readonly MainMenuRuntimeModel _model = new MainMenuRuntimeModel();

        public event Action StateChanged;

        public event Action<MainMenuRoute> RouteConfirmed;

        public bool IsIntroVisible => _model.IsIntroVisible;

        public IReadOnlyList<MenuEntryData> VisibleEntries => _model.VisibleEntries;

        public int SelectedIndex => _model.SelectedIndex;

        public MenuEntryData SelectedEntry => _model.SelectedEntry;

        private IMainMenuStateProvider StateProvider => _stateProviderSource as IMainMenuStateProvider;

        private void Awake()
        {
            // A co-op session lasts one run; back at the menu everyone is a single player again.
            Heartforge.Gameplay.Coop.CoopSession.End();

            if (_flowData == null)
            {
                enabled = false;
                return;
            }

            _model.Initialize(_flowData, ResolveInitialState());
            StateChanged?.Invoke();
        }

        // Playtest 2026-09-27: "changing profile can not have Continue". The menu resolved its
        // state once in Awake and never again, so after switching to a profile with no saved run
        // the entry list was still the *previous* profile's - Continue stayed on the menu and
        // resuming it would have loaded a run that belongs to someone else. HasSeenTutorial and the
        // meta-progression unlock are per-profile in exactly the same way, so the whole state is
        // re-resolved rather than just the one flag.
        private int _appliedProfileIndex = -1;
        private int _pendingProfileIndex = -1;

        // Polled, not event-driven - and that is the whole point of the second attempt at this.
        //
        // The first fix (2026-09-27) subscribed to ProfileSelection.ActiveProfileChanged in OnEnable
        // and unsubscribed in OnDisable. That looks correct and is not: the Profile panel is a UI
        // panel drawn over this menu, and while it is open this component can be disabled - so the
        // switch fires with nobody listening, OnEnable re-subscribes afterwards, and the change is
        // simply lost. Continue survived the swap exactly as before (playtest 2026-09-28).
        //
        // Comparing the index every frame cannot miss a switch, however it happened and whoever was
        // enabled at the time. It costs one int compare per frame.
        private void Update()
        {
            if (_flowData == null)
            {
                return;
            }

            var activeIndex = SaveSystem.ProfileSelection.ActiveIndex;

            if (activeIndex == _appliedProfileIndex)
            {
                return;
            }

            // One frame of grace: LocalProfileSaveManager clears its per-profile caches from the
            // change event, and reading inline can still hit the previous profile's cached run.
            if (_pendingProfileIndex != activeIndex)
            {
                _pendingProfileIndex = activeIndex;
                return;
            }

            _appliedProfileIndex = activeIndex;
            ApplyState(ResolveInitialState());
        }

        public void ApplyState(MainMenuState state)
        {
            _model.ApplyState(state);
            StateChanged?.Invoke();
        }

        public bool AcknowledgeIntro()
        {
            var changed = _model.TryDismissIntro();

            if (changed)
            {
                StateChanged?.Invoke();
            }

            return changed;
        }

        // The large rows at the top of the column (MAIN_MENU_2026-10-26 P1-1): Continue, New Run and
        // Tutorial; everything after them is a quiet row. MainMenuFlowData orders them first.
        public int PrimaryEntryCount
        {
            get
            {
                var count = 0;

                for (var index = 0; index < VisibleEntries.Count; index++)
                {
                    var route = VisibleEntries[index] != null ? VisibleEntries[index].Route : MainMenuRoute.Quit;

                    // Owner 2026-09-22: Tutorial gets its own line again, beside Continue and New
                    // Run, instead of sitting in the row of global routes.
                    if (route != MainMenuRoute.Continue && route != MainMenuRoute.NewRun && route != MainMenuRoute.Tutorial)
                    {
                        break;
                    }

                    count++;
                }

                return count;
            }
        }

        public bool MoveSelection(int direction)
        {
            var changed = _model.TryMoveSelection(direction);

            if (changed)
            {
                StateChanged?.Invoke();
            }

            return changed;
        }

        public bool SelectIndex(int index)
        {
            var changed = _model.TrySelectIndex(index);

            if (changed)
            {
                StateChanged?.Invoke();
            }

            return changed;
        }

        public bool ConfirmSelection()
        {
            if (_model.IsIntroVisible)
            {
                return AcknowledgeIntro();
            }

            if (!_model.TryConfirmSelection(out var route))
            {
                return false;
            }

            RouteConfirmed?.Invoke(route);
            return true;
        }

        private MainMenuState ResolveInitialState()
        {
            if (StateProvider != null)
            {
                return StateProvider.GetCurrentState();
            }

            return _fallbackState;
        }
    }
}