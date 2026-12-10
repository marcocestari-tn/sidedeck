package app.sidedeck.shell;

import java.io.ByteArrayOutputStream;
import java.io.InputStream;
import java.net.HttpURLConnection;
import java.net.Inet4Address;
import java.net.InetAddress;
import java.net.InterfaceAddress;
import java.net.NetworkInterface;
import java.net.URL;
import java.util.ArrayList;
import java.util.Collections;
import java.util.List;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;
import java.util.concurrent.atomic.AtomicReference;

/**
 * Il PC con SideDeck, visto dal dispositivo: dov'e' sulla rete di casa, e se in questo momento risponde.
 * Si chiede solo «posso entrare?» (/api/session): e' l'unica domanda a cui il servizio risponde anche a chi non
 * e' ancora abbinato, la stessa che fa la pagina in un browser.
 */
final class Pc {
    /** La porta su cui SideDeck ascolta se non la si cambia. */
    static final int PORT = 8750;

    /** Riceve i cambiamenti: il PC e' sparito, il PC e' tornato. Viene chiamato dal thread che controlla. */
    interface Listener {
        void pcChanged(boolean up);
    }

    /** Ogni quanto si chiede al PC se c'e'. */
    private static final int EVERY_MS = 5000;
    /** Quante risposte mancate di fila prima di dire che non c'e' piu' (un riavvio del servizio non conta). */
    private static final int MISSES = 6;

    /** Il PC risponde: l'ultima cosa che si sa. */
    static volatile boolean up = true;

    private Pc() {
    }

    /** Il servizio di SideDeck risponde davvero a quell'indirizzo (non basta che la porta sia aperta). */
    static boolean answers(String base, int connectMs, int readMs) {
        HttpURLConnection c = null;
        try {
            c = (HttpURLConnection) new URL(base + "/api/session").openConnection();
            c.setConnectTimeout(connectMs);
            c.setReadTimeout(readMs);
            c.setUseCaches(false);
            if (c.getResponseCode() != 200) return false;
            ByteArrayOutputStream body = new ByteArrayOutputStream();
            try (InputStream in = c.getInputStream()) {
                byte[] chunk = new byte[1024];
                for (int n; body.size() < 4096 && (n = in.read(chunk)) > 0; ) body.write(chunk, 0, n);
            }
            String said = body.toString("UTF-8");
            return said.contains("\"paired\"") && said.contains("\"settings\"");
        } catch (Exception e) {
            return false;
        } finally {
            if (c != null) c.disconnect();
        }
    }

    /** Un controllo che gira finche' non lo si ferma. */
    static final class Watch {
        private volatile boolean running = true;
        private final Thread thread;

        Watch(String base, Listener listener) {
            thread = new Thread(() -> {
                int misses = 0;
                while (running) {
                    if (answers(base, 2500, 2500)) {
                        misses = 0;
                        if (!up) {
                            up = true;
                            listener.pcChanged(true);
                        }
                    } else if (up && ++misses >= MISSES) {
                        up = false;
                        listener.pcChanged(false);
                    }
                    try {
                        Thread.sleep(EVERY_MS);
                    } catch (InterruptedException e) {
                        return;
                    }
                }
            }, "sidedeck-watch");
            thread.start();
        }

        void stop() {
            running = false;
            thread.interrupt();
        }
    }

    /**
     * Cerca SideDeck sulla rete a cui il dispositivo e' collegato: chiede lo stato a tutti gli indirizzi vicini
     * al proprio, tutti insieme. Restituisce l'indirizzo del primo che risponde («http://192.168.1.10:8750»),
     * oppure null. Dura al massimo qualche secondo.
     */
    static String find() {
        List<String> candidates = new ArrayList<>();
        try {
            for (NetworkInterface net : Collections.list(NetworkInterface.getNetworkInterfaces())) {
                if (!net.isUp() || net.isLoopback()) continue;
                for (InterfaceAddress a : net.getInterfaceAddresses()) {
                    InetAddress mine = a.getAddress();
                    // Solo reti di casa (192.168…, 10…, 172.16…): niente rete del telefono, niente indirizzi pubblici.
                    if (!(mine instanceof Inet4Address) || !mine.isSiteLocalAddress()) continue;
                    byte[] b = mine.getAddress();
                    for (int host = 1; host < 255; host++) {
                        if (host == (b[3] & 0xFF)) continue;
                        candidates.add("http://" + (b[0] & 0xFF) + "." + (b[1] & 0xFF) + "." + (b[2] & 0xFF) + "." + host + ":" + PORT);
                    }
                }
            }
        } catch (Exception e) {
            return null;
        }
        if (candidates.isEmpty()) return null;

        AtomicReference<String> found = new AtomicReference<>();
        ExecutorService pool = Executors.newFixedThreadPool(64);
        for (String base : candidates)
            pool.execute(() -> {
                if (found.get() == null && answers(base, 700, 1500)) found.compareAndSet(null, base);
            });
        pool.shutdown();
        try {
            long until = System.currentTimeMillis() + 12000;
            while (found.get() == null && !pool.awaitTermination(100, TimeUnit.MILLISECONDS) && System.currentTimeMillis() < until) {
                // si aspetta il primo che risponde, o che abbiano finito tutti
            }
        } catch (InterruptedException e) {
            // interrotti: vale quello che si e' trovato finora
        }
        pool.shutdownNow();
        return found.get();
    }
}
