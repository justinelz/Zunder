package de.myfire.zunder.widget;

import android.app.PendingIntent;
import android.appwidget.AppWidgetManager;
import android.appwidget.AppWidgetProvider;
import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.net.Uri;
import android.os.Build;
import android.widget.RemoteViews;
import android.widget.Toast;

import org.json.JSONObject;

public class ZunderWidgetProvider extends AppWidgetProvider {
    static final String ACTION_REFRESH = "de.myfire.zunder.widget.REFRESH";
    static final String ACTION_ITEM = "de.myfire.zunder.widget.ITEM";
    static final String EXTRA_TASK = "task";
    static final String EXTRA_KIND = "kind"; // "toggle" | "open"

    static int flags(boolean mutable) {
        int f = PendingIntent.FLAG_UPDATE_CURRENT;
        if (Build.VERSION.SDK_INT >= 31) f |= mutable ? PendingIntent.FLAG_MUTABLE : PendingIntent.FLAG_IMMUTABLE;
        return f;
    }

    static String titleFor(String scope) {
        switch (scope) {
            case "assigned": return "Mir zugewiesen";
            case "important": return "Wichtig";
            default: return "Mein Tag";
        }
    }

    static void updateAll(Context c) {
        AppWidgetManager m = AppWidgetManager.getInstance(c);
        int[] ids = m.getAppWidgetIds(new ComponentName(c, ZunderWidgetProvider.class));
        for (int id : ids) update(c, m, id);
        m.notifyAppWidgetViewDataChanged(ids, R.id.list);
    }

    static void update(Context c, AppWidgetManager m, int id) {
        RemoteViews v = new RemoteViews(c.getPackageName(), R.layout.widget);
        String scope = Api.scope(c, id);
        v.setTextViewText(R.id.title, titleFor(scope));

        Intent svc = new Intent(c, WidgetService.class);
        svc.putExtra(AppWidgetManager.EXTRA_APPWIDGET_ID, id);
        svc.setData(Uri.parse(svc.toUri(Intent.URI_INTENT_SCHEME)));
        v.setRemoteAdapter(R.id.list, svc);
        v.setEmptyView(R.id.list, R.id.empty);

        if (!Api.configured(c)) {
            v.setTextViewText(R.id.empty, "Tippen, um das Widget mit deinem Zunder-Server zu verbinden");
            Intent cfg = new Intent(c, ConfigActivity.class);
            cfg.putExtra(AppWidgetManager.EXTRA_APPWIDGET_ID, id);
            v.setOnClickPendingIntent(R.id.empty, PendingIntent.getActivity(c, 1000 + id, cfg, flags(false)));
        } else {
            v.setTextViewText(R.id.empty, "Alles erledigt 🎉");
        }

        // Kopf: Titel öffnet App, Aktualisieren, Plus öffnet App zum Hinzufügen
        Intent open = new Intent(Intent.ACTION_VIEW, Uri.parse(Api.server(c) + "/#/" + ("today".equals(scope) ? "myday" : scope)));
        if (Api.configured(c)) v.setOnClickPendingIntent(R.id.title, PendingIntent.getActivity(c, 2000 + id, open, flags(false)));
        Intent add = new Intent(Intent.ACTION_VIEW, Uri.parse(Api.server(c) + "/#/myday"));
        if (Api.configured(c)) v.setOnClickPendingIntent(R.id.add, PendingIntent.getActivity(c, 3000 + id, add, flags(false)));
        Intent refresh = new Intent(c, ZunderWidgetProvider.class).setAction(ACTION_REFRESH);
        v.setOnClickPendingIntent(R.id.refresh, PendingIntent.getBroadcast(c, 4000 + id, refresh, flags(false)));

        // Vorlage für Klicks auf Listeneinträge
        Intent item = new Intent(c, ZunderWidgetProvider.class).setAction(ACTION_ITEM);
        v.setPendingIntentTemplate(R.id.list, PendingIntent.getBroadcast(c, 5000 + id, item, flags(true)));

        m.updateAppWidget(id, v);
    }

    @Override
    public void onUpdate(Context c, AppWidgetManager m, int[] ids) {
        for (int id : ids) update(c, m, id);
        m.notifyAppWidgetViewDataChanged(ids, R.id.list);
    }

    @Override
    public void onReceive(Context c, Intent intent) {
        super.onReceive(c, intent);
        String a = intent.getAction();
        if (ACTION_REFRESH.equals(a)) {
            updateAll(c);
        } else if (ACTION_ITEM.equals(a)) {
            String task = intent.getStringExtra(EXTRA_TASK);
            String kind = intent.getStringExtra(EXTRA_KIND);
            if (task == null) return;
            if ("open".equals(kind)) {
                Intent open = new Intent(Intent.ACTION_VIEW, Uri.parse(Api.server(c) + "/#/task/" + task));
                open.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
                try { c.startActivity(open); } catch (Exception ignored) {}
                return;
            }
            final PendingResult pr = goAsync();
            new Thread(() -> {
                try {
                    Api.post(c, "/widget/toggle", new JSONObject().put("id", task));
                } catch (Exception e) {
                    new android.os.Handler(android.os.Looper.getMainLooper()).post(() ->
                        Toast.makeText(c, "Zunder: " + e.getMessage(), Toast.LENGTH_SHORT).show());
                } finally {
                    updateAll(c);
                    pr.finish();
                }
            }).start();
        }
    }

    @Override
    public void onDeleted(Context c, int[] ids) {
        for (int id : ids) Api.prefs(c).edit().remove("scope_" + id).apply();
    }
}
