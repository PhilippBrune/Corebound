using UnityEngine;

namespace Heartforge.Input
{
    // Playtest 0.2.0: "playing with the controller needs to disable the mouse", and "the game should
    // recognise the leading input". The leading input is the one the scene's reader last heard - the
    // same flag the button glyphs follow - so the hints and the cursor always agree. While a gamepad
    // leads, the cursor hides and hover stops moving selections; moving the mouse takes it back.
    public sealed class PointerGate : MonoBehaviour
    {
        private const int ReaderLookupInterval = 30;

        private static PointerGate s_instance;
        private HeartforgeInputReader _reader;
        private bool? _shown;

        public static bool PadLeading { get; private set; }

        // The aim reticle draws its own cursor in combat and hides the system one.
        public static bool HiddenByGameplay { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void CreateAtStart()
        {
            if (s_instance != null)
            {
                return;
            }

            var root = new GameObject("PointerGate");
            DontDestroyOnLoad(root);
            s_instance = root.AddComponent<PointerGate>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            s_instance = null;
            PadLeading = false;
            HiddenByGameplay = false;
        }

        private void Update()
        {
            if ((_reader == null || !_reader.isActiveAndEnabled) && Time.frameCount % ReaderLookupInterval == 0)
            {
                _reader = HeartforgeInputReader.FindPrimary();
            }

            PadLeading = _reader != null && _reader.IsUsingGamepad;
            var show = !PadLeading && !HiddenByGameplay;

            // Written only on a change, so nothing else that sets the cursor is fought every frame.
            if (_shown != show)
            {
                _shown = show;
                Cursor.visible = show;
            }
        }
    }
}
