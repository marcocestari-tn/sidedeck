package app.sidedeck.shell;

import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Service;
import android.content.Context;
import android.content.Intent;
import android.net.wifi.WifiManager;
import android.os.Handler;
import android.os.IBinder;
import android.os.Looper;
import android.os.PowerManager;
import android.util.Log;

/**
 * Tiene d'occhio il PC anche a schermo spento, per riaccenderlo quando il PC torna. Serve solo sui dispositivi
 * che fanno da pannello fisso (vedi MainActivity.wakes): e' un servizio «in primo piano», con la sua notifica,
 * perche' Android non lo fermi, e tiene svegli processore e Wi-Fi: pensato per un dispositivo sempre in carica.
 */
public class WatchService extends Service {
    static final String TAG = "SideDeck";

    /** La schermata, quando c'e': le si dice subito ogni cambiamento. */
    static volatile MainActivity screen;

    private final Handler main = new Handler(Looper.getMainLooper());
    private PowerManager power;
    private PowerManager.WakeLock cpu;
    private WifiManager.WifiLock wifi;
    private Pc.Watch watch;
    /** L'indirizzo che si sta tenendo d'occhio. */
    private String watched;

    @Override
    public void onCreate() {
        super.onCreate();
        power = (PowerManager) getSystemService(Context.POWER_SERVICE);
        cpu = power.newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "sidedeck:watch");
        cpu.acquire();
        wifi = ((WifiManager) getApplicationContext().getSystemService(Context.WIFI_SERVICE)).createWifiLock(WifiManager.WIFI_MODE_FULL_HIGH_PERF, "sidedeck:watch");
        wifi.acquire();

        NotificationManager notes = getSystemService(NotificationManager.class);
        notes.createNotificationChannel(new NotificationChannel("watch", "Collegamento con il PC", NotificationManager.IMPORTANCE_LOW));
        PendingIntent open = PendingIntent.getActivity(this, 0, new Intent(this, MainActivity.class), PendingIntent.FLAG_IMMUTABLE);
        startForeground(1, new Notification.Builder(this, "watch")
                .setSmallIcon(android.R.drawable.stat_notify_sync_noanim)
                .setContentTitle("SideDeck")
                .setContentText("Aspetta il PC: riaccende lo schermo quando torna.")
                .setContentIntent(open)
                .setOngoing(true)
                .build());
    }

    @Override
    public int onStartCommand(Intent intent, int flags, int startId) {
        // L'indirizzo e' quello che la schermata ha messo da parte: vale anche quando Android fa ripartire il servizio da solo.
        String base = getSharedPreferences("shell", MODE_PRIVATE).getString("url", null);
        if (base != null && !base.equals(watched)) {
            if (watch != null) watch.stop();
            watched = base;
            watch = new Pc.Watch(base, up -> main.post(() -> {
                Log.i(TAG, up ? "il PC e' tornato" : "il PC non risponde piu'");
                if (up) wake();
                MainActivity s = screen;
                if (s != null) s.pcChanged(up);
            }));
        }
        return START_STICKY;
    }

    @Override
    public void onDestroy() {
        if (watch != null) watch.stop();
        if (cpu.isHeld()) cpu.release();
        if (wifi.isHeld()) wifi.release();
        super.onDestroy();
    }

    @Override
    public IBinder onBind(Intent intent) {
        return null;
    }

    /** Riaccende lo schermo. Da li' in poi lo tiene acceso la schermata, finche' il PC risponde. */
    @SuppressWarnings("deprecation")
    private void wake() {
        Log.i(TAG, "riaccendo lo schermo, era " + (power.isInteractive() ? "acceso" : "spento"));
        power.newWakeLock(PowerManager.SCREEN_BRIGHT_WAKE_LOCK | PowerManager.ACQUIRE_CAUSES_WAKEUP | PowerManager.ON_AFTER_RELEASE, "sidedeck:wake").acquire(5000);
    }
}
