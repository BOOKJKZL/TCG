using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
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
    private static async void RequestAndroidExit()
    {
        try
        {
            await Awaitable.MainThreadAsync();
            // Android owns the process lifetime. Keep the accessibility tree intact for resume.
            using var bridge = new AndroidJavaClass("com.personal.universalgacha.ConfirmedExitBridge");
            bridge.CallStatic("moveToBackground", AndroidApplication.currentActivity);
        }
        catch (System.Exception exception)
        {
            Debug.LogException(exception);
        }
    }
#endif
}
