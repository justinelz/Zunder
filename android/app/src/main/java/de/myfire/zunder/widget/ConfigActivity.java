package de.myfire.zunder.widget;

import android.app.Activity;
import android.appwidget.AppWidgetManager;
import android.content.Intent;
import android.graphics.Color;
import android.graphics.Typeface;
import android.net.Uri;
import android.os.Bundle;
import android.text.InputType;
import android.view.Gravity;
import android.view.ViewGroup;
import android.widget.Button;
import android.widget.EditText;
import android.widget.LinearLayout;
import android.widget.RadioButton;
import android.widget.RadioGroup;
import android.widget.ScrollView;
import android.widget.TextView;

import org.json.JSONObject;

/**
 * Einrichtung des Widgets.
 * - Normal: Server-Adresse + API-Schlüssel eintragen (oder die Widget-Adresse aus Zunder → Einstellungen einfügen)
 * - Komfortabel: In der Zunder-Web-App auf „Android-Widget verbinden“ tippen → öffnet zunderwidget://setup?server=…&token=…
 */
public class ConfigActivity extends Activity {
    int widgetId = AppWidgetManager.INVALID_APPWIDGET_ID;
    EditText server, token;
    TextView status;
    RadioGroup scope;

    @Override
    protected void onCreate(Bundle b) {
        super.onCreate(b);
        Intent in = getIntent();
        widgetId = in.getIntExtra(AppWidgetManager.EXTRA_APPWIDGET_ID, AppWidgetManager.INVALID_APPWIDGET_ID);
        setResult(RESULT_CANCELED, new Intent().putExtra(AppWidgetManager.EXTRA_APPWIDGET_ID, widgetId));

        int pad = dp(20);
        LinearLayout l = new LinearLayout(this);
        l.setOrientation(LinearLayout.VERTICAL);
        l.setPadding(pad, pad * 2, pad, pad);

        TextView h = new TextView(this);
        h.setText("🔥 Zunder Widget");
        h.setTextSize(24);
        h.setTypeface(Typeface.DEFAULT_BOLD);
        l.addView(h);

        TextView info = new TextView(this);
        info.setText("Am einfachsten: In der Zunder-App unter Einstellungen → Widget & Integrationen auf „Android-Widget verbinden“ tippen. "
            + "Oder hier die Server-Adresse und deinen API-Schlüssel eintragen (bzw. die komplette Widget-Adresse ins erste Feld einfügen).");
        info.setPadding(0, dp(8), 0, dp(16));
        l.addView(info);

        server = field(l, "Server-Adresse (z. B. https://aufgaben.myfire.de)", Api.server(this), InputType.TYPE_TEXT_VARIATION_URI);
        token = field(l, "API-Schlüssel", Api.token(this), InputType.TYPE_TEXT_VARIATION_VISIBLE_PASSWORD);

        TextView sl = new TextView(this);
        sl.setText("Anzeigen:");
        sl.setPadding(0, dp(12), 0, dp(4));
        l.addView(sl);
        scope = new RadioGroup(this);
        String[][] opts = { { "today", "Mein Tag + heute fällig" }, { "assigned", "Mir zugewiesen" }, { "important", "Wichtig" } };
        String cur = Api.scope(this, widgetId);
        for (int i = 0; i < opts.length; i++) {
            RadioButton rb = new RadioButton(this);
            rb.setId(100 + i);
            rb.setTag(opts[i][0]);
            rb.setText(opts[i][1]);
            scope.addView(rb);
            if (opts[i][0].equals(cur)) rb.setChecked(true);
        }
        if (scope.getCheckedRadioButtonId() == -1) ((RadioButton) scope.getChildAt(0)).setChecked(true);
        l.addView(scope);

        Button save = new Button(this);
        save.setText("Verbinden & speichern");
        save.setOnClickListener(v -> save());
        LinearLayout.LayoutParams bp = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT);
        bp.topMargin = dp(16);
        l.addView(save, bp);

        status = new TextView(this);
        status.setPadding(0, dp(12), 0, 0);
        status.setGravity(Gravity.CENTER_HORIZONTAL);
        l.addView(status);

        ScrollView sv = new ScrollView(this);
        sv.addView(l);
        setContentView(sv);

        // Aus Link: zunderwidget://setup?server=...&token=...
        Uri data = in.getData();
        if (data != null && "zunderwidget".equals(data.getScheme())) {
            String s = data.getQueryParameter("server");
            String t = data.getQueryParameter("token");
            if (s != null) server.setText(s);
            if (t != null) token.setText(t);
            if (s != null && t != null) save();
        }
    }

    EditText field(LinearLayout l, String hint, String value, int type) {
        TextView lab = new TextView(this);
        lab.setText(hint);
        lab.setPadding(0, dp(8), 0, dp(2));
        l.addView(lab);
        EditText e = new EditText(this);
        e.setSingleLine(true);
        e.setInputType(InputType.TYPE_CLASS_TEXT | type);
        e.setText(value);
        l.addView(e);
        return e;
    }

    int dp(int v) { return Math.round(v * getResources().getDisplayMetrics().density); }

    void save() {
        String s = server.getText().toString().trim();
        String t = token.getText().toString().trim();
        // Komplette Widget-URL eingefügt? → zerlegen
        if (s.contains("/api/widget")) {
            Uri u = Uri.parse(s);
            if (t.isEmpty() && u.getQueryParameter("token") != null) t = u.getQueryParameter("token");
            s = u.getScheme() + "://" + u.getAuthority();
        }
        if (!s.startsWith("http")) s = "https://" + s;
        while (s.endsWith("/")) s = s.substring(0, s.length() - 1);
        RadioButton rb = findViewById(scope.getCheckedRadioButtonId());
        String sc = rb != null ? (String) rb.getTag() : "today";
        Api.prefs(this).edit().putString("server", s).putString("token", t).putString("scope", sc)
            .putString("scope_" + widgetId, sc).apply();
        status.setTextColor(Color.GRAY);
        status.setText("Prüfe Verbindung …");
        final String fs = s;
        new Thread(() -> {
            String msg;
            boolean ok;
            try {
                JSONObject r = Api.get(this, "/widget?limit=1");
                msg = "✅ Verbunden als " + r.optString("user") + " – Widget ist bereit.";
                ok = true;
            } catch (Exception e) {
                msg = "❌ Keine Verbindung zu " + fs + ": " + e.getMessage();
                ok = false;
            }
            final String m = msg;
            final boolean success = ok;
            runOnUiThread(() -> {
                status.setTextColor(success ? Color.parseColor("#2f9e44") : Color.parseColor("#e03131"));
                status.setText(m);
                ZunderWidgetProvider.updateAll(this);
                if (success && widgetId != AppWidgetManager.INVALID_APPWIDGET_ID) {
                    setResult(RESULT_OK, new Intent().putExtra(AppWidgetManager.EXTRA_APPWIDGET_ID, widgetId));
                    finish();
                }
            });
        }).start();
    }
}
