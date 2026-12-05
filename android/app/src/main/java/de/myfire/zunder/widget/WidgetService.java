package de.myfire.zunder.widget;

import android.appwidget.AppWidgetManager;
import android.content.Context;
import android.content.Intent;
import android.graphics.Color;
import android.widget.RemoteViews;
import android.widget.RemoteViewsService;

import org.json.JSONArray;
import org.json.JSONObject;

import java.text.SimpleDateFormat;
import java.util.ArrayList;
import java.util.Calendar;
import java.util.Date;
import java.util.List;
import java.util.Locale;

public class WidgetService extends RemoteViewsService {
    @Override
    public RemoteViewsFactory onGetViewFactory(Intent intent) {
        return new Factory(getApplicationContext(), intent.getIntExtra(AppWidgetManager.EXTRA_APPWIDGET_ID, 0));
    }

    static class Factory implements RemoteViewsFactory {
        final Context c;
        final int widgetId;
        final List<JSONObject> items = new ArrayList<>();

        Factory(Context c, int widgetId) { this.c = c; this.widgetId = widgetId; }

        @Override public void onCreate() {}
        @Override public void onDestroy() { items.clear(); }
        @Override public int getCount() { return items.size(); }
        @Override public RemoteViews getLoadingView() { return null; }
        @Override public int getViewTypeCount() { return 1; }
        @Override public long getItemId(int i) { return i; }
        @Override public boolean hasStableIds() { return false; }

        @Override
        public void onDataSetChanged() {
            if (!Api.configured(c)) { items.clear(); return; }
            try {
                JSONObject r = Api.get(c, "/widget?limit=40&scope=" + Api.enc(Api.scope(c, widgetId)));
                JSONArray a = r.getJSONArray("items");
                items.clear();
                for (int i = 0; i < a.length(); i++) items.add(a.getJSONObject(i));
                // Zähler im Kopf aktualisieren
                RemoteViews head = new RemoteViews(c.getPackageName(), R.layout.widget);
                head.setTextViewText(R.id.count, r.optInt("count", 0) > 0 ? String.valueOf(r.optInt("count")) : "");
                AppWidgetManager.getInstance(c).partiallyUpdateAppWidget(widgetId, head);
            } catch (Exception e) {
                // Offline: letzte Liste behalten
            }
        }

        static String fmtDue(String date, String time) {
            if (date == null || date.isEmpty() || "null".equals(date)) return "";
            try {
                SimpleDateFormat f = new SimpleDateFormat("yyyy-MM-dd", Locale.GERMANY);
                Date d = f.parse(date);
                Calendar today = Calendar.getInstance();
                String t = f.format(today.getTime());
                today.add(Calendar.DAY_OF_YEAR, 1);
                String tm = f.format(today.getTime());
                String s;
                if (date.equals(t)) s = "Heute";
                else if (date.equals(tm)) s = "Morgen";
                else s = new SimpleDateFormat("EE, d. MMM", Locale.GERMANY).format(d);
                return (time != null && !time.isEmpty() && !"null".equals(time)) ? s + ", " + time : s;
            } catch (Exception e) { return date; }
        }

        @Override
        public RemoteViews getViewAt(int i) {
            RemoteViews v = new RemoteViews(c.getPackageName(), R.layout.widget_item);
            if (i >= items.size()) return v;
            JSONObject t = items.get(i);
            v.setTextViewText(R.id.item_title, t.optString("title"));
            StringBuilder meta = new StringBuilder();
            String list = t.optString("list", "");
            if (!list.isEmpty()) meta.append(t.optString("listIcon", "")).append(' ').append(list);
            String due = fmtDue(t.optString("dueDate", null), t.optString("dueTime", null));
            if (!due.isEmpty()) meta.append(meta.length() > 0 ? "  ·  " : "").append(due);
            int steps = t.optInt("steps", 0);
            if (steps > 0) meta.append("  ·  ").append(t.optInt("stepsDone", 0)).append('/').append(steps);
            v.setTextViewText(R.id.item_meta, meta.toString());
            v.setTextColor(R.id.item_meta, t.optBoolean("overdue") ? Color.parseColor("#FFFF6B6B") : Color.parseColor("#FF8A7E74"));
            v.setViewVisibility(R.id.star, t.optBoolean("starred") ? android.view.View.VISIBLE : android.view.View.GONE);
            v.setImageViewResource(R.id.check, R.drawable.check_off);

            Intent toggle = new Intent();
            toggle.putExtra(ZunderWidgetProvider.EXTRA_TASK, t.optString("id"));
            toggle.putExtra(ZunderWidgetProvider.EXTRA_KIND, "toggle");
            v.setOnClickFillInIntent(R.id.check, toggle);
            Intent open = new Intent();
            open.putExtra(ZunderWidgetProvider.EXTRA_TASK, t.optString("id"));
            open.putExtra(ZunderWidgetProvider.EXTRA_KIND, "open");
            v.setOnClickFillInIntent(R.id.body, open);
            return v;
        }
    }
}
