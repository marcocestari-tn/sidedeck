package app.sidedeck.shell;

import android.app.Activity;
import android.app.AlertDialog;
import android.app.KeyguardManager;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.pm.ActivityInfo;
import android.graphics.Color;
import android.os.Bundle;
import android.os.PowerManager;
import android.text.InputType;
import android.util.Log;
import android.view.Gravity;
import android.view.View;
import android.webkit.CookieManager;
import android.webkit.JavascriptInterface;
import android.webkit.WebResourceError;
import android.webkit.WebResourceRequest;
import android.webkit.WebSettings;
import android.webkit.WebView;
import android.webkit.WebViewClient;
import android.widget.EditText;
import android.widget.TextView;

/**
 * L'unica schermata: la dashboard del PC a tutto schermo. Tiene acceso lo schermo finche' il PC risponde ed e' lei
 * quella davanti, e lo lascia spegnere ad Android (col suo tempo di attesa) quando il PC sparisce.
 *
 * La prima volta cerca da sola il PC sulla rete di casa; poi la pagina del PC chiede il codice di abbinamento,
 * come in un browser: e' la stessa pagina, quindi non c'e' un secondo modo di abbinarsi da tenere allineato.
 */
public class MainActivity extends Activity {
    private WebView web;
    private SharedPreferences prefs;
    private String url;
    /** La pagina e' stata caricata dal PC (e non e' rimasta a meta' perche' il PC non c'era). */
    private boolean loaded;
    /**
     * Il dispositivo fa da pannello fisso: quando il PC torna gli si riaccende lo schermo (WatchService). Vale per
     * chi non ha un blocco schermo; un telefono col PIN si spegne e basta, e lo si riaccende prendendolo in mano.
     */
    private boolean wakes;
    /** Dove non c'e' WatchService, il controllo gira solo mentre la schermata e' davanti. */
    private Pc.Watch watch;
    /**
     * Quello che tiene acceso lo schermo: un blocco chiesto direttamente ad Android, che vale dall'istante in cui lo
     * si prende. Non la proprieta' «tieni acceso» della finestra: quella Android la applica quando rifa' i conti
     * delle finestre, e dopo una riaccensione e' capitato che lo facesse solo a schermo ormai rispento.
     */
    private PowerManager.WakeLock awake;
    /** La schermata e' quella davanti: tra onResume e onPause. */
    private boolean front;

    @Override
    @SuppressWarnings("deprecation")
    protected void onCreate(Bundle saved) {
        super.onCreate(saved);
        // Rilasciandolo riparte il tempo di attesa di Android: lo schermo non si spegne di colpo.
        awake = getSystemService(PowerManager.class).newWakeLock(PowerManager.SCREEN_BRIGHT_WAKE_LOCK | PowerManager.ON_AFTER_RELEASE, "sidedeck:screen");
        awake.setReferenceCounted(false);
        wakes = !getSystemService(KeyguardManager.class).isDeviceSecure();
        if (wakes) {
            // Riaccendendosi lo schermo si torna qui, senza passare da altro.
            setShowWhenLocked(true);
            setTurnScreenOn(true);
        }

        web = new WebView(this);
        web.setBackgroundColor(Color.BLACK);
        WebSettings s = web.getSettings();
        s.setJavaScriptEnabled(true);
        s.setDomStorageEnabled(true);
        s.setMediaPlaybackRequiresUserGesture(false);
        web.setWebViewClient(new WebViewClient() {
            @Override
            public void onPageFinished(WebView view, String at) {
                if (!at.startsWith("http")) return;
                loaded = true;
                // L'abbinamento e' un cookie: va su disco subito, non quando capita.
                CookieManager.getInstance().flush();
            }

            @Override
            public void onReceivedError(WebView view, WebResourceRequest request, WebResourceError error) {
                if (!request.isForMainFrame()) return;
                // Il PC non c'e': schermo nero, e si riprova quando torna.
                loaded = false;
                view.loadUrl("about:blank");
            }
        });

        prefs = getSharedPreferences("shell", MODE_PRIVATE);
        // La pagina trova questo oggetto e capisce di essere dentro l'app: parte da sola, e a schermo intero, schermo
        // acceso e verso lascia pensare l'app. Va messo prima di caricare la pagina.
        web.addJavascriptInterface(new Page(), "SideDeckShell");
        turn(prefs.getString("orientation", ""));

        // L'indirizzo del PC lo decide solo chi ha il dispositivo in mano (la ricerca, o la finestra qui sotto): la
        // schermata e' apribile da qualunque altra app, e non deve farsi dire da fuori dove andare.
        url = prefs.getString("url", null);
        if (url == null) search();
        else begin();
    }

    /**
     * Quello che la pagina puo' chiedere all'app: solo il verso dello schermo. Lo vede qualunque pagina caricata
     * qui dentro, quindi non ci va altro, e quello che arriva si confronta con un elenco chiuso.
     */
    private final class Page {
        /** Il verso per cui la dashboard e' disegnata: «portrait», «landscape», o vuoto per seguire il dispositivo. */
        @JavascriptInterface
        public void orientation(String verse) {
            String wanted = "portrait".equals(verse) || "landscape".equals(verse) ? verse : "";
            runOnUiThread(() -> {
                if (wanted.equals(prefs.getString("orientation", ""))) return;
                // Ricordato, cosi' al prossimo avvio lo schermo e' gia' nel verso giusto prima che arrivi la pagina.
                prefs.edit().putString("orientation", wanted).apply();
                turn(wanted);
            });
        }
    }

    /** Tiene lo schermo in quel verso (dritto o capovolto, come lo si appoggia), o lo lascia seguire il dispositivo. */
    private void turn(String verse) {
        setRequestedOrientation("portrait".equals(verse) ? ActivityInfo.SCREEN_ORIENTATION_SENSOR_PORTRAIT
                : "landscape".equals(verse) ? ActivityInfo.SCREEN_ORIENTATION_SENSOR_LANDSCAPE
                : ActivityInfo.SCREEN_ORIENTATION_UNSPECIFIED);
    }

    /** Senza barra finale, cosi' ci si attacca il resto dell'indirizzo. */
    private static String clean(String address) {
        address = address.trim();
        if (!address.startsWith("http")) address = "http://" + address;
        if (address.indexOf(':', 7) < 0) address += ":" + Pc.PORT;
        while (address.endsWith("/")) address = address.substring(0, address.length() - 1);
        return address;
    }

    /** La prima volta: si cerca il PC sulla rete, senza chiedere niente. */
    private void search() {
        TextView note = new TextView(this);
        note.setText("Cerco SideDeck sulla rete…");
        note.setTextColor(0x99FFFFFF);
        note.setTextSize(22);
        note.setGravity(Gravity.CENTER);
        note.setBackgroundColor(Color.BLACK);
        setContentView(note);
        new Thread(() -> {
            String found = Pc.find();
            runOnUiThread(() -> {
                if (isFinishing() || isDestroyed()) return;
                if (found != null) {
                    Log.i(WatchService.TAG, "PC trovato sulla rete");
                    remember(found);
                } else {
                    ask();
                }
            });
        }, "sidedeck-find").start();
    }

    /** Non si e' trovato da solo (PC spento, accesso dalla rete chiuso, un'altra rete): riprovare o scriverlo. */
    private void ask() {
        EditText field = new EditText(this);
        field.setInputType(InputType.TYPE_CLASS_TEXT | InputType.TYPE_TEXT_VARIATION_URI);
        field.setHint("192.168.1.10");
        new AlertDialog.Builder(this)
                .setTitle("Non trovo SideDeck")
                .setMessage("Il PC deve essere acceso, sulla stessa rete, e con «Accesso dalla rete locale» attivo nelle impostazioni di SideDeck. "
                        + "Se è tutto a posto puoi scrivere qui il suo indirizzo: è quello che l'editor mostra in «Abbina un dispositivo».")
                .setView(field)
                .setCancelable(false)
                .setNegativeButton("Cerca di nuovo", (d, w) -> search())
                .setPositiveButton("Apri", (d, w) -> {
                    if (field.getText().toString().trim().isEmpty()) search();
                    else remember(clean(field.getText().toString()));
                })
                .show();
    }

    private void remember(String address) {
        url = address;
        prefs.edit().putString("url", url).apply();
        begin();
    }

    private void begin() {
        setContentView(web);
        hideBars();
        if (wakes) startForegroundService(new Intent(this, WatchService.class));
        else startWatch();
        web.loadUrl(url + "/");
    }

    @Override
    protected void onResume() {
        super.onResume();
        front = true;
        WatchService.screen = this;
        if (url != null && !wakes) startWatch();
        pcChanged(Pc.up);
    }

    @Override
    protected void onPause() {
        front = false;
        if (WatchService.screen == this) WatchService.screen = null;
        if (watch != null) {
            watch.stop();
            watch = null;
        }
        // Con un'altra app davanti, o a schermo spento, lo schermo non e' piu' affare di questa schermata.
        keepOn(false);
        super.onPause();
    }

    private void startWatch() {
        if (watch != null) return;
        // Tornando davanti si riparte dal «c'e'»: se il PC non risponde lo si scopre in mezzo minuto.
        Pc.up = true;
        watch = new Pc.Watch(url, up -> runOnUiThread(() -> {
            // Una risposta arrivata quando la schermata non e' piu' davanti non conta.
            if (front) pcChanged(up);
        }));
    }

    /** Il PC c'e' o non c'e' piu': finche' c'e' lo schermo resta acceso, poi lo spegne Android col suo tempo. */
    void pcChanged(boolean up) {
        Log.i(WatchService.TAG, up ? "schermo tenuto acceso" : "schermo lasciato spegnere");
        keepOn(up);
        if (up && !loaded && url != null) web.loadUrl(url + "/");
    }

    private void keepOn(boolean on) {
        if (on) awake.acquire();
        else if (awake.isHeld()) awake.release();
    }

    @Override
    public void onWindowFocusChanged(boolean focused) {
        super.onWindowFocusChanged(focused);
        if (focused) hideBars();
    }

    /** Tutto lo schermo alla dashboard: le barre di Android tornano solo strisciando dal bordo. */
    @SuppressWarnings("deprecation")
    private void hideBars() {
        getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY
                | View.SYSTEM_UI_FLAG_FULLSCREEN | View.SYSTEM_UI_FLAG_HIDE_NAVIGATION
                | View.SYSTEM_UI_FLAG_LAYOUT_STABLE | View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN | View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION);
    }
}
