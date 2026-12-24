using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Accessibility;
using UnityEngine.Android;
#endif

internal static class ConfirmedApplicationExit
{
    public static void Request()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        RequestAndroidExit();
#else
        Application.Quit();
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static bool exitPending;

    private static async void RequestAndroidExit()
    {
        await Awaitable.MainThreadAsync();
        if (exitPending)
            return;

        exitPending = true;
        try
        {
            using var surface = AndroidApplication.unityPlayer.Call<AndroidJavaObject>("getSurfaceView");
            using var bridge = new AndroidJavaClass("com.personal.universalgacha.ConfirmedExitBridge");
            using var removal = bridge.CallStatic<AndroidJavaObject>("prepare", surface);

            // Let the activation callback unwind. Never block either thread on the other.
            do
            {
                await Awaitable.NextFrameAsync();
            } while (!removal.Call<bool>("isDone"));

            // FutureTask.get reports a failed UI operation before we tear down the hierarchy.
            using var result = removal.Call<AndroidJavaObject>("get");
            if (AssistiveSupport.activeHierarchy != null)
                AssistiveSupport.activeHierarchy = null;
            Application.Quit();
        }
        catch (System.Exception exception)
        {
            exitPending = false;
            Debug.LogException(exception);
        }
    }
#endif
}
