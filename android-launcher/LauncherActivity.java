package io.github.otosanx.spellbox.launcher;

import android.app.Activity;
import android.content.ActivityNotFoundException;
import android.content.Intent;
import android.os.Bundle;
import android.widget.Toast;

public final class LauncherActivity extends Activity {
    @Override
    protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        Intent phoneBox = getPackageManager().getLaunchIntentForPackage("net.oxog.phonebox.deskpanel");
        if (phoneBox == null) {
            showMissingPhoneBox();
        } else {
            try {
                startActivity(phoneBox);
            } catch (ActivityNotFoundException error) {
                showMissingPhoneBox();
            }
        }
        finish();
    }

    private void showMissingPhoneBox() {
        Toast.makeText(this, "Install official PhoneBox to open your panel.", Toast.LENGTH_LONG).show();
    }
}
