using UnityEngine;
using UnityEngine.EventSystems;

namespace Nobet.UnityAdapter
{
    /// <summary>
    /// Makes sure a camera, an EventSystem and the controller exist whenever a scene loads,
    /// so pressing Play in any scene (even an empty one) starts the game.
    /// </summary>
    public static class GameBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            QualitySettings.resolutionScalingFixedDPIFactor = 1f;
            ScalableBufferManager.ResizeBuffers(1f, 1f);
            if (!Application.isEditor)
            {
                var display = Screen.currentResolution;
                Screen.SetResolution(display.width, display.height, FullScreenMode.FullScreenWindow);
            }
            if (Object.FindAnyObjectByType<DispatchController>() != null) return;

            if (Camera.main == null)
            {
                var cam = new GameObject("Main Camera", typeof(Camera)).GetComponent<Camera>();
                cam.tag = "MainCamera";
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = Color.black;
            }

            if (Object.FindAnyObjectByType<EventSystem>() == null)
                new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

            new GameObject("NobetGame", typeof(DispatchController));
        }
    }
}
