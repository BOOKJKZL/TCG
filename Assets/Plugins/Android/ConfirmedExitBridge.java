package com.personal.universalgacha;

import android.app.Activity;
import android.app.Application;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.SystemClock;
import android.util.Log;
import android.view.View;

/** Only for a confirmed exit. Keep the Android UI callback entirely in Java. */
public final class ConfirmedExitBridge implements Runnable, Application.ActivityLifecycleCallbacks,
        View.OnAttachStateChangeListener {
    private static final String TAG = "ConfirmedExitBridge";
    // Finishing a bottom-edge Recents gesture can bring the game back to the front
    // even after Android accepts moveTaskToBack. Defer the only move, never retry it.
    private static final long GESTURE_SETTLE_MS = 500;
    private static final long MAX_REQUEST_AGE_MS = 1500;

    private static ConfirmedExitBridge pending;
    private final Activity activity;
    private final Handler main = new Handler(Looper.getMainLooper());
    private final long requestedAt = SystemClock.uptimeMillis();
    private View decor;
    private int taskId;

    private ConfirmedExitBridge(Activity activity) {
        this.activity = activity;
    }

    public static synchronized void moveToBackground(Activity activity) {
        if (activity == null) throw new IllegalArgumentException("Missing game activity");
        if (pending != null && pending.activity == activity) return;

        // Post even on the UI thread so the current accessibility action can return first.
        ConfirmedExitBridge request = new ConfirmedExitBridge(activity);
        // Subscribe before posting: a fast pause/resume can finish before the UI queue runs.
        // Activity synchronizes its callback registry. All window access stays on the UI thread.
        if (Build.VERSION.SDK_INT >= 29) {
            try {
                activity.registerActivityLifecycleCallbacks(request);
            } catch (RuntimeException failure) {
                Log.w(TAG, "Could not watch the game lifecycle", failure);
                return;
            }
        }
        try {
            if (!request.main.post(request)) {
                throw new IllegalStateException("Android UI thread is shutting down");
            }
            pending = request;
        } finally {
            if (Build.VERSION.SDK_INT >= 29 && pending != request) {
                activity.unregisterActivityLifecycleCallbacks(request);
            }
        }
    }

    @Override
    public void run() {
        boolean waiting = false;
        try {
            if (!isCurrent() || activity.isFinishing() || activity.isDestroyed()) return;
            if (Build.VERSION.SDK_INT >= 29) {
                if (SystemClock.uptimeMillis() - requestedAt > MAX_REQUEST_AGE_MS) return;
                if (decor == null) {
                    taskId = activity.getTaskId();
                    View view = activity.getWindow().getDecorView();
                    if (!view.isAttachedToWindow() || taskId < 0) return;
                    decor = view;
                    decor.addOnAttachStateChangeListener(this);
                    waiting = main.postDelayed(this, GESTURE_SETTLE_MS);
                    if (!waiting) Log.w(TAG, "Android UI thread is shutting down");
                    return;
                }
                if (activity.getTaskId() != taskId || activity.getWindow().getDecorView() != decor
                        || !decor.isAttachedToWindow() || !activity.hasWindowFocus()) return;
            }
            if (!activity.moveTaskToBack(true)) {
                Log.w(TAG, "Android declined to move the game to the background");
            }
        } catch (RuntimeException failure) {
            Log.w(TAG, "Could not move the game to the background", failure);
        } finally {
            if (!waiting) cancel();
        }
    }

    private boolean isCurrent() {
        synchronized (ConfirmedExitBridge.class) {
            return pending == this;
        }
    }

    private void cancel() {
        synchronized (ConfirmedExitBridge.class) {
            if (pending == this) pending = null;
        }
        if (Build.VERSION.SDK_INT >= 29) {
            main.removeCallbacks(this);
            activity.unregisterActivityLifecycleCallbacks(this);
            if (decor != null) {
                decor.removeOnAttachStateChangeListener(this);
                decor = null;
            }
        }
    }

    // A pause invalidates this request even if the same Activity resumes immediately.
    @Override public void onActivityPrePaused(Activity a) { cancel(); }
    @Override public void onActivityPaused(Activity a) { cancel(); }
    @Override public void onActivityStopped(Activity a) { cancel(); }
    @Override public void onActivityDestroyed(Activity a) { cancel(); }
    @Override public void onActivityResumed(Activity a) { cancel(); }
    @Override public void onViewDetachedFromWindow(View v) { cancel(); }
    @Override public void onViewAttachedToWindow(View v) {}
    @Override public void onActivityCreated(Activity a, Bundle state) {}
    @Override public void onActivityStarted(Activity a) {}
    @Override public void onActivitySaveInstanceState(Activity a, Bundle state) {}
}
