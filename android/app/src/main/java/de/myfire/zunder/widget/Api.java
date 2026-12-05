package de.myfire.zunder.widget;

import android.content.Context;
import android.content.SharedPreferences;

import org.json.JSONObject;

import java.io.ByteArrayOutputStream;
import java.io.InputStream;
import java.io.OutputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.net.URLEncoder;
import java.nio.charset.StandardCharsets;

/** Kleine HTTP-Hilfe für die Zunder-API (Authorization: Bearer <API-Schlüssel>). */
final class Api {
    static final String PREFS = "zunder";

    static SharedPreferences prefs(Context c) {
        return c.getSharedPreferences(PREFS, Context.MODE_PRIVATE);
    }

    static String server(Context c) {
        String s = prefs(c).getString("server", "");
        while (s.endsWith("/")) s = s.substring(0, s.length() - 1);
        return s;
    }

    static String token(Context c) { return prefs(c).getString("token", ""); }

    static String scope(Context c, int widgetId) {
        return prefs(c).getString("scope_" + widgetId, prefs(c).getString("scope", "today"));
    }

    static boolean configured(Context c) { return !server(c).isEmpty() && !token(c).isEmpty(); }

    static JSONObject get(Context c, String path) throws Exception {
        return request(c, "GET", path, null);
    }

    static JSONObject post(Context c, String path, JSONObject body) throws Exception {
        return request(c, "POST", path, body);
    }

    static JSONObject request(Context c, String method, String path, JSONObject body) throws Exception {
        HttpURLConnection con = (HttpURLConnection) new URL(server(c) + "/api" + path).openConnection();
        con.setRequestMethod(method);
        con.setConnectTimeout(8000);
        con.setReadTimeout(10000);
        con.setRequestProperty("Authorization", "Bearer " + token(c));
        con.setRequestProperty("Accept", "application/json");
        if (body != null) {
            con.setDoOutput(true);
            con.setRequestProperty("Content-Type", "application/json; charset=utf-8");
            try (OutputStream os = con.getOutputStream()) { os.write(body.toString().getBytes(StandardCharsets.UTF_8)); }
        }
        int code = con.getResponseCode();
        InputStream is = code < 400 ? con.getInputStream() : con.getErrorStream();
        ByteArrayOutputStream bo = new ByteArrayOutputStream();
        if (is != null) {
            byte[] buf = new byte[8192];
            int n;
            while ((n = is.read(buf)) > 0) bo.write(buf, 0, n);
            is.close();
        }
        con.disconnect();
        String txt = bo.toString("UTF-8");
        if (code >= 400) {
            String msg = "HTTP " + code;
            try { msg = new JSONObject(txt).optString("error", msg); } catch (Exception ignored) {}
            throw new Exception(msg);
        }
        return txt.isEmpty() ? new JSONObject() : new JSONObject(txt);
    }

    static String enc(String s) {
        try { return URLEncoder.encode(s, "UTF-8"); } catch (Exception e) { return s; }
    }

    private Api() {}
}
