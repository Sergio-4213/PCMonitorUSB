package com.pcmonitorusb.deck;

import android.content.Context;
import android.util.AttributeSet;
import android.view.MotionEvent;
import android.view.ViewConfiguration;
import android.widget.FrameLayout;

/** Frame that turns a horizontal swipe over its children (the deck tiles) into page changes. */
public final class SwipeFrame extends FrameLayout {
    public interface Listener { void onSwipe(int direction); }

    private final int slop;
    private float downX, downY;
    private boolean dragging;
    private Listener listener;

    public SwipeFrame(Context context) { this(context, null); }

    public SwipeFrame(Context context, AttributeSet attrs) {
        super(context, attrs);
        slop = ViewConfiguration.get(context).getScaledTouchSlop() * 2;
    }

    public void setListener(Listener listener) { this.listener = listener; }

    @Override public boolean onInterceptTouchEvent(MotionEvent event) {
        switch (event.getActionMasked()) {
            case MotionEvent.ACTION_DOWN:
                downX = event.getX();
                downY = event.getY();
                dragging = false;
                return false;
            case MotionEvent.ACTION_MOVE:
                float dx = event.getX() - downX, dy = event.getY() - downY;
                if (!dragging && Math.abs(dx) > slop && Math.abs(dx) > Math.abs(dy) * 1.5f) dragging = true;
                return dragging;
            default:
                return false;
        }
    }

    @Override public boolean onTouchEvent(MotionEvent event) {
        int action = event.getActionMasked();
        if (action == MotionEvent.ACTION_DOWN) return true;
        if (action == MotionEvent.ACTION_UP && dragging) {
            float dx = event.getX() - downX;
            dragging = false;
            if (listener != null && Math.abs(dx) > getWidth() / 8f) listener.onSwipe(dx < 0 ? 1 : -1);
            return true;
        }
        if (action == MotionEvent.ACTION_CANCEL) dragging = false;
        return dragging;
    }
}
