package com.personal.universalgacha;

import android.app.Activity;
import android.graphics.Rect;
import android.os.Build;
import android.view.View;
import android.view.WindowInsets;

public final class KeyboardOcclusion {
    private KeyboardOcclusion() {}

    public static float read(Activity activity, View gameSurface, boolean legacyKeyboardVisible) {
        if (activity == null || gameSurface == null || !gameSurface.isAttachedToWindow()) return 0f;
        int height = gameSurface.getHeight();
        if (height <= 0) return 0f;

        int visibleBottom;
        if (Build.VERSION.SDK_INT >= 30) {
            WindowInsets insets = gameSurface.getRootWindowInsets();
            int imeType = WindowInsets.Type.ime();
            if (insets == null || !insets.isVisible(imeType)) return 0f;
            int inset = insets.getInsets(imeType).bottom;
            if (inset <= 0) return 0f;
            visibleBottom = activity.getWindowManager().getCurrentWindowMetrics().getBounds().bottom - inset;
        } else {
            if (!legacyKeyboardVisible) return 0f;
            Rect visible = new Rect();
            gameSurface.getWindowVisibleDisplayFrame(visible);
            if (visible.isEmpty()) return 0f;
            visibleBottom = visible.bottom;
        }

        int[] location = new int[2];
        gameSurface.getLocationOnScreen(location);
        int surfaceBottom = location[1] + height;
        // Android may already resize the game surface. Offset only the part it still covers.
        return Math.max(0f, Math.min(1f, (surfaceBottom - visibleBottom) / (float) height));
    }
}
