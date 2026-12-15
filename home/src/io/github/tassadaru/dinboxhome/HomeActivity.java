package io.github.tassadaru.dinboxhome;

import android.app.Activity;
import android.content.Intent;
import android.os.Bundle;
import android.os.SystemClock;
import android.provider.Settings;
import android.view.Gravity;
import android.view.View;
import android.widget.Button;
import android.widget.LinearLayout;
import android.widget.TextView;

/**
 * Android's home screen in Dinbox for Windows. Android opens it when it has started and whenever
 * Home is pressed; it opens Dinbox straight away. If Dinbox comes straight back (it closed or
 * crashed within a few seconds) twice in a row, it stops and shows buttons instead of looping.
 */
public class HomeActivity extends Activity {
    static final String DINBOX = "tv.dinboxtv.stb";
    static final long QUICK_MS = 5000;

    long lastStart;     // SystemClock.elapsedRealtime() of the last automatic start, 0 = none
    int quickReturns;   // times in a row Dinbox came back to Home within QUICK_MS
    TextView status;

    @Override
    protected void onCreate(Bundle state) {
        super.onCreate(state);
        LinearLayout root = new LinearLayout(this);
        root.setOrientation(LinearLayout.VERTICAL);
        root.setGravity(Gravity.CENTER);
        root.setBackgroundColor(0xFF131D2D);

        status = new TextView(this);
        status.setTextColor(0xFFFFFFFF);
        status.setTextSize(22);
        status.setGravity(Gravity.CENTER);
        status.setPadding(48, 48, 48, 48);
        status.setText("Dinbox");
        root.addView(status);

        Button open = new Button(this);
        open.setText("Open Dinbox");
        open.setOnClickListener(new View.OnClickListener() {
            @Override public void onClick(View v) { quickReturns = 0; openDinbox(); }
        });
        root.addView(open);

        Button settings = new Button(this);
        settings.setText("Android settings");
        settings.setOnClickListener(new View.OnClickListener() {
            @Override public void onClick(View v) {
                try { startActivity(new Intent(Settings.ACTION_SETTINGS)); } catch (RuntimeException ignored) { }
            }
        });
        root.addView(settings);

        setContentView(root);
        open.requestFocus();
    }

    @Override
    protected void onResume() {
        super.onResume();
        long now = SystemClock.elapsedRealtime();
        if (lastStart != 0) {
            if (now - lastStart < QUICK_MS) quickReturns++;
            else quickReturns = 0;
        }
        if (quickReturns >= 2) {
            status.setText("Dinbox closed right after it started.\nPress Open Dinbox to try again.");
            return;
        }
        openDinbox();
    }

    void openDinbox() {
        Intent intent = getPackageManager().getLeanbackLaunchIntentForPackage(DINBOX);
        if (intent == null) intent = getPackageManager().getLaunchIntentForPackage(DINBOX);
        if (intent == null) {
            status.setText("Dinbox isn't installed yet.\nDinbox for Windows installs it when it starts.");
            return;
        }
        status.setText("Opening Dinbox…");
        intent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
        lastStart = SystemClock.elapsedRealtime();
        try {
            startActivity(intent);
        } catch (RuntimeException e) {
            status.setText("Dinbox couldn't open:\n" + e.getMessage());
        }
    }

    @Override
    public void onBackPressed() {
        // This is the home screen: Back has nowhere to go.
    }
}
