package com.pcmonitorusb.network;

import com.pcmonitorusb.model.MediaState;
import com.pcmonitorusb.model.PanelConfig;
import com.pcmonitorusb.model.StatsSnapshot;

import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

import java.io.BufferedReader;
import java.io.ByteArrayOutputStream;
import java.io.IOException;
import java.io.InputStream;
import java.io.InputStreamReader;
import java.io.OutputStream;
import java.net.HttpURLConnection;
import java.net.URL;
import java.nio.charset.StandardCharsets;

public final class ApiClient {
    private static final int MAX_RESPONSE_CHARS = 131072;
    private static final int MAX_ART_BYTES = 3 * 1024 * 1024;
    private volatile int port;
    private volatile String token;

    public ApiClient(int port, String token) {
        this.port = port;
        this.token = token == null ? "" : token;
    }

    public void configure(int newPort, String newToken) {
        port = newPort;
        token = newToken == null ? "" : newToken;
    }

    public StatsSnapshot fetchStats() throws IOException, JSONException {
        JSONObject root = new JSONObject(request("GET", "/api/stats", null));
        StatsSnapshot result = new StatsSnapshot();
        JSONObject cpu = root.optJSONObject("cpu");
        JSONObject gpu = root.optJSONObject("gpu");
        JSONObject ram = root.optJSONObject("ram");
        JSONObject network = root.optJSONObject("network");
        JSONObject disk = root.optJSONObject("disk");
        if (cpu != null) {
            result.cpu.name = cpu.optString("name", "CPU");
            result.cpu.temperature = number(cpu, "temperature");
            result.cpu.usage = number(cpu, "usage");
            result.cpu.clock = number(cpu, "clock");
            result.cpu.power = number(cpu, "power");
        }
        if (gpu != null) {
            result.gpu.name = gpu.optString("name", "GPU");
            result.gpu.temperature = number(gpu, "temperature");
            result.gpu.hotspot = number(gpu, "hotspot");
            result.gpu.usage = number(gpu, "usage");
            result.gpu.clock = number(gpu, "clock");
            result.gpu.vramClock = number(gpu, "vramClock");
            result.gpu.vramUsed = number(gpu, "vramUsed");
            result.gpu.vramTotal = number(gpu, "vramTotal");
            result.gpu.power = number(gpu, "power");
            result.gpu.fanRPM = number(gpu, "fanRPM");
            result.gpu.fanPercent = number(gpu, "fanPercent");
        }
        if (ram != null) {
            result.ram.used = number(ram, "used");
            result.ram.total = number(ram, "total");
            result.ram.usage = number(ram, "usage");
        }
        if (network != null) {
            result.network.download = number(network, "download");
            result.network.upload = number(network, "upload");
        }
        if (disk != null) {
            result.disk.activity = number(disk, "activity");
            result.disk.mainUsage = number(disk, "mainUsage");
        }
        result.fps = number(root, "fps");
        return result;
    }

    public PanelConfig fetchConfig() throws IOException, JSONException {
        JSONObject root = new JSONObject(request("GET", "/api/config", null));
        PanelConfig config = new PanelConfig();
        config.language = root.optString("language", "");
        config.accentColor = root.optString("accentColor", "#2AC7DA");
        config.updateIntervalMs = root.optInt("updateIntervalMs", 1000);
        config.showCpu = root.optBoolean("showCpu", true);
        config.showGpu = root.optBoolean("showGpu", true);
        config.showRam = root.optBoolean("showRam", true);
        config.showVram = root.optBoolean("showVram", true);
        config.showNetwork = root.optBoolean("showNetwork", false);
        config.showDisk = root.optBoolean("showDisk", false);
        config.showFps = root.optBoolean("showFps", false);
        JSONObject temperatures = root.optJSONObject("temperatures");
        if (temperatures != null) {
            config.cpuElevated = temperatures.optDouble("cpuElevated", 75);
            config.cpuCritical = temperatures.optDouble("cpuCritical", 90);
            config.gpuElevated = temperatures.optDouble("gpuElevated", 75);
            config.gpuCritical = temperatures.optDouble("gpuCritical", 90);
        }
        JSONObject wake = root.optJSONObject("wakeOnLan");
        if (wake != null) {
            config.wakeOnLanEnabled = wake.optBoolean("enabled", true);
            config.wakeOnLanAvailable = wake.optBoolean("available", false);
            config.wakeComputerName = wake.optString("computerName", "");
            config.wakeMacAddress = wake.optString("macAddress", "");
            config.wakeBroadcastAddress = wake.optString("broadcastAddress", "");
            config.wakePort = wake.optInt("port", 9);
            config.wakeReason = wake.optString("reason", "");
        }
        JSONArray buttons = root.optJSONArray("buttons");
        if (buttons != null) {
            for (int i = 0; i < buttons.length(); i++) {
                JSONObject item = buttons.optJSONObject(i);
                if (item == null) continue;
                String id = item.optString("id", "");
                if (id.length() == 0) continue;
                config.buttons.add(new PanelConfig.PanelButton(id, item.optString("label", id), item.optString("icon", ""), item.optBoolean("available", true), item.optBoolean("custom", id.startsWith("custom_"))));
            }
        }
        return config;
    }

    public boolean sendCommand(String command) {
        try {
            JSONObject body = new JSONObject();
            body.put("command", command);
            request("POST", "/api/command", body.toString());
            return true;
        } catch (Exception ignored) {
            return false;
        }
    }

    /** @return null when the server predates the media API (HTTP 404). */
    public MediaState fetchMedia() throws IOException, JSONException {
        String text;
        try {
            text = request("GET", "/api/media", null);
        } catch (NotFound missing) {
            MediaState old = new MediaState();
            old.supported = false;
            return old;
        }
        JSONObject root = new JSONObject(text);
        MediaState state = new MediaState();
        state.supported = true;
        state.available = root.optBoolean("available", false);
        state.hasSession = root.optBoolean("hasSession", false);
        state.title = string(root, "title");
        state.artist = string(root, "artist");
        state.album = string(root, "album");
        state.app = string(root, "app");
        state.status = root.optString("status", "none");
        state.position = number(root, "position");
        state.duration = number(root, "duration");
        state.canPlayPause = root.optBoolean("canPlayPause", true);
        state.canNext = root.optBoolean("canNext", true);
        state.canPrevious = root.optBoolean("canPrevious", true);
        state.artId = string(root, "artId");
        state.volume = root.isNull("volume") ? -1 : root.optInt("volume", -1);
        state.muted = root.optBoolean("muted", false);
        return state;
    }

    /** Album art bytes (JPEG/PNG), at most 3 MB; null when there is none. */
    public byte[] fetchMediaArt(String artId) {
        HttpURLConnection connection = null;
        try {
            URL url = new URL("http://127.0.0.1:" + port + "/api/media/art?id=" + java.net.URLEncoder.encode(artId, "UTF-8"));
            connection = (HttpURLConnection) url.openConnection();
            connection.setConnectTimeout(900);
            connection.setReadTimeout(3000);
            connection.setUseCaches(false);
            if (token.length() > 0) connection.setRequestProperty("X-PCMonitor-Token", token);
            if (connection.getResponseCode() != 200) return null;
            try (InputStream input = connection.getInputStream()) {
                ByteArrayOutputStream output = new ByteArrayOutputStream(64 * 1024);
                byte[] buffer = new byte[16 * 1024];
                int read;
                while ((read = input.read(buffer)) >= 0) {
                    if (output.size() + read > MAX_ART_BYTES) return null;
                    output.write(buffer, 0, read);
                }
                return output.toByteArray();
            }
        } catch (IOException ignored) {
            return null;
        } finally {
            if (connection != null) connection.disconnect();
        }
    }

    public boolean mediaControl(String action) {
        try {
            JSONObject body = new JSONObject();
            body.put("action", action);
            request("POST", "/api/media/control", body.toString());
            return true;
        } catch (Exception ignored) {
            return false;
        }
    }

    public boolean setVolume(int level) {
        try {
            JSONObject body = new JSONObject();
            body.put("level", Math.max(0, Math.min(100, level)));
            request("POST", "/api/media/volume", body.toString());
            return true;
        } catch (Exception ignored) {
            return false;
        }
    }

    public boolean setMuted(boolean muted) {
        try {
            JSONObject body = new JSONObject();
            body.put("muted", muted);
            request("POST", "/api/media/volume", body.toString());
            return true;
        } catch (Exception ignored) {
            return false;
        }
    }

    private static final class NotFound extends IOException {
        NotFound() { super("HTTP 404"); }
    }

    private String request(String method, String path, String body) throws IOException {
        HttpURLConnection connection = null;
        try {
            URL url = new URL("http://127.0.0.1:" + port + path);
            connection = (HttpURLConnection) url.openConnection();
            connection.setRequestMethod(method);
            connection.setConnectTimeout(900);
            connection.setReadTimeout(900);
            connection.setUseCaches(false);
            connection.setRequestProperty("Accept", "application/json");
            if (token.length() > 0) connection.setRequestProperty("X-PCMonitor-Token", token);
            if (body != null) {
                byte[] bytes = body.getBytes(StandardCharsets.UTF_8);
                connection.setDoOutput(true);
                connection.setFixedLengthStreamingMode(bytes.length);
                connection.setRequestProperty("Content-Type", "application/json; charset=utf-8");
                try (OutputStream output = connection.getOutputStream()) {
                    output.write(bytes);
                }
            }
            int code = connection.getResponseCode();
            InputStream stream = code >= 200 && code < 300 ? connection.getInputStream() : connection.getErrorStream();
            String response = readLimited(stream);
            if (code == 404) throw new NotFound();
            if (code < 200 || code >= 300) throw new IOException("HTTP " + code);
            return response;
        } finally {
            if (connection != null) connection.disconnect();
        }
    }

    private static String readLimited(InputStream stream) throws IOException {
        if (stream == null) return "";
        StringBuilder builder = new StringBuilder(2048);
        char[] buffer = new char[2048];
        try (BufferedReader reader = new BufferedReader(new InputStreamReader(stream, StandardCharsets.UTF_8), 4096)) {
            int read;
            while ((read = reader.read(buffer)) >= 0) {
                if (builder.length() + read > MAX_RESPONSE_CHARS) throw new IOException("Response is too large");
                builder.append(buffer, 0, read);
            }
        }
        return builder.toString();
    }

    private static String string(JSONObject object, String key) {
        return object.isNull(key) ? "" : object.optString(key, "");
    }

    private static double number(JSONObject object, String key) {
        if (object.isNull(key)) return Double.NaN;
        return object.optDouble(key, Double.NaN);
    }
}
