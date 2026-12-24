package com.personal.universalgacha;

import android.os.Handler;
import android.os.Looper;
import android.view.SurfaceView;
import android.view.View;
import java.util.concurrent.FutureTask;

/** Only for a confirmed exit. Keep the Android UI callback entirely in Java. */
public final class ConfirmedExitBridge implements Runnable {
    private final SurfaceView surface;

    private ConfirmedExitBridge(SurfaceView surface) {
        this.surface = surface;
    }

    public static FutureTask<Void> prepare(SurfaceView surface) {
        if (surface == null) throw new IllegalArgumentException("Missing game surface");
        FutureTask<Void> removal = new FutureTask<>(new ConfirmedExitBridge(surface), null);
        if (!new Handler(Looper.getMainLooper()).post(removal)) {
            throw new IllegalStateException("Android UI thread is shutting down");
        }
        return removal;
    }

    @Override
    public void run() {
        // Unity installs both a virtual node provider and a touch exploration listener.
        surface.setOnHoverListener(null);
        surface.setAccessibilityDelegate(null);
        surface.setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO_HIDE_DESCENDANTS);
    }
}
