<p align="center">
  <img src="docs/icona.png" width="96" height="96" alt="Icona Trasferisci Ovunque">
</p>

<h1 align="center">Trasferisci Ovunque</h1>

<p align="center">
  <strong>Copia, sposta e verifica file o cartelle su Windows tra dischi, USB e rete</strong><br>
  Un solo eseguibile leggero con hash al volo (<code>XXH64</code> / <code>SHA-256</code>), ripresa a metà file, copia multi-destinazione e modalità dedicata per salvare dati da dischi danneggiati.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Versione-2.0.1-38bdf8?style=flat-square" alt="Versione 2.0.1">
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011-0ea5e9?style=flat-square" alt="Windows 10 e 11">
  <img src="https://img.shields.io/badge/C%23%20%2B%20WPF-.exe%20senza%20dipendenze-2563eb?style=flat-square" alt="C# e WPF eseguibile senza dipendenze">
  <img src="https://img.shields.io/badge/Prove%20offline-24%20superate-22c55e?style=flat-square" alt="24 prove offline superate">
</p>

<p align="center">
  <a href="https://github.com/Matt92Gd/trasferisci-ovunque/releases/latest"><strong>Scarica</strong></a>
  &nbsp;·&nbsp;
  <a href="#-anteprima">Anteprima</a>
  &nbsp;·&nbsp;
  <a href="#-funzioni-principali">Funzioni</a>
  &nbsp;·&nbsp;
  <a href="#-installazione-rapida">Installazione</a>
  &nbsp;·&nbsp;
  <a href="#-dati-e-privacy">Dati e privacy</a>
</p>

---

## 📸 Anteprima

<p align="center">
  <img src="docs/screenshot-finestra.png" width="100%" alt="Dashboard Trasferimenti di Trasferisci Ovunque v2 con grafico velocità, coda e dettaglio file per file con checksum">
</p>
<p align="center">
  <sub><b>Dashboard Trasferimenti</b> — Coda con filtri rapidi, grafico velocità in tempo reale, spazio residuo dopo la copia e micro-barre con checksum per ogni file.</sub>
</p>

<table>
  <tr>
    <td width="50%" align="center">
      <img src="docs/screenshot-nuovo.png" width="100%" alt="Vista guidata Nuovo trasferimento in 3 passi con drop zone, dischi rapidi, preferiti, multi-destinazione e scelta COPIA/SPOSTA">
      <br><sub><b>Nuovo trasferimento (3 passi)</b> — Drop zone, dischi rapidi, multi-destinazione e scelta chiara COPIA / SPOSTA.</sub>
    </td>
    <td width="50%" align="center">
      <img src="docs/screenshot-dischi.png" width="100%" alt="Vista Dischi e Rete con panoramica dischi collegati e connessione NAS">
      <br><sub><b>Dischi e Rete</b> — Tutti i dischi a colpo d'occhio con scelta diretta Origine/Destinazione e accesso NAS.</sub>
    </td>
  </tr>
</table>

---

## 📥 Installazione rapida

1. Scarica **`TrasferisciOvunque.exe`** dall'ultima [Release](https://github.com/Matt92Gd/trasferisci-ovunque/releases/latest) (oppure compila da sorgente con `compila.ps1`).
2. Mettilo in una cartella a tua scelta e avvialo con doppio clic (nessuna installazione richiesta).
3. Trascina file o cartelle direttamente nella finestra, scegli una o più destinazioni (dischi interni, USB, rete `\\server\cartella`) e premi **Avvia subito**.
4. Facoltativo: in *Opzioni avanzate* puoi aggiungerlo al menu tasto destro **Invia a → Trasferisci Ovunque** di Esplora File senza toccare il registro di sistema.

> [!NOTE]
> - **Requisiti:** Windows 10 o Windows 11 64 bit (.NET Framework 4.8 è già integrato nel sistema; non serve installare nulla).
> - **Avviso SmartScreen:** l'eseguibile non ha una firma commerciale a pagamento, quindi al primo avvio Windows può mostrare *«PC protetto da Windows»*. Clicca **Ulteriori informazioni → Esegui comunque** (oppure compila tu stesso il file dal codice sorgente con `compila.ps1`).
> - **Nessuna sorpresa:** finché non premi **Parti** nel riepilogo, non viene copiato né eliminato alcun file. Puoi anche usare **Simula** per provare a vuoto.

---

## ✨ Funzioni principali

### ⚡ Motore nativo con hash al volo e ripresa a metà file
- **Impronta calcolata mentre copia (`XXH64` o `SHA-256`):** legge l'origine una sola volta, calcola il checksum in streaming e riverifica la copia su disco prima di confermare il file.
- **Scrittura atomica (`.trasf.part`):** un file ottiene il nome definitivo **solo** a copia e verifica riuscite; blackout o cavi staccati non lasciano mai file corrotti col nome vero.
- **Ripresa a metà del singolo file:** se un file grande si interrompe, alla ripartenza il motore controlla i byte già scritti e continua esattamente da dove era rimasto.
- **Pausa e Riprendi istantanei:** metti in pausa un trasferimento in qualsiasi momento senza perdere la sessione né i file già verificati.

### 🛡️ Garanzie di sicurezza prima e dopo
- **COPIA è sempre la scelta predefinita:** gli originali restano intatti al loro posto.
- **SPOSTA verificato al 100%:** attiva automaticamente la verifica hash su disco per ogni file e rimuove gli originali **solo** se tutta l'operazione riesce senza errori (gli originali rimossi con SPOSTA non passano dal Cestino).
- **Riepilogo preventivo obbligatorio:** calcola lo spazio reale sui cluster di ogni volume di destinazione, blocca l'avvio se lo spazio non basta o se due lavori scrivono sullo stesso file, e chiede sempre come gestire i file già presenti ma diversi.

### 🗂️ Multi-destinazione e verifica archivi
- **Copia su più dischi in una sola lettura:** aggiungi una seconda destinazione (`+ 2ª destinazione`) per fare il doppio backup di foto o video leggendo l'origine una volta sola.
- **Elenchi checksum (`.xxh64` / `.sha256`):** salva automaticamente le impronte nella destinazione e usa la scheda **Verifica file** per controllare anche mesi dopo se qualche file è stato alterato o manca.
- **Esclusioni rapide:** salta file o cartelle per nome o pattern (`*.tmp; node_modules; Thumbs.db`), senza il problema dei nomi corti 8.3 di Windows.

### 🛟 Modalità Disco danneggiato
- **Solo COPIA, un file alla volta:** motore dedicato che non insiste sui settori illeggibili e rinuncia al singolo file se il disco non risponde per 30 secondi.
- **Resistente a blocchi e riavvii:** ricorda i file illeggibili in `danneggiati.txt` (così se stacchi e ricolleghi l'USB o riavvii il PC, riparte saltando subito il file guasto) e crea l'elenco `file_da_recuperare_….txt`.

### 🎛️ Profili di velocità e comodità
- **Quattro profili:** **Delicata** (non satura NAS o dischi condivisi), **Normale** (1 flusso, ideale per video), **Veloce (4x)** (4 flussi paralleli per SSD e tanti file piccoli) e **Disco danneggiato**.
- **Fine lavoro automatico:** tiene sveglio il PC durante la coda, riproduce un suono, invia una notifica numerica opzionale via `ntfy` al telefono e può sospendere o spegnere il PC con 60 secondi di conto alla rovescia annullabile.

---

## 🔒 Dati e privacy

- **Tutto resta in locale:** impostazioni e preferiti (`config.json`), coda (`queue.json`), registro file illeggibili (`danneggiati.txt`) e resoconti leggibili in italiano (`logs\`) restano nella cartella del programma e sono esclusi da Git.
- **Zero telemetria:** l'app non invia nulla online; usa la rete solo se scegli un percorso `\\server\cartella` o se attivi manualmente la notifica `ntfy.sh` (che trasmette **solo conteggi numerici**, mai nomi di file o percorsi).

---

## 🔧 Sviluppo, prove e build

Tutto si compila e si testa su qualsiasi Windows 10/11 senza installare SDK esterni (usa `csc.exe` di .NET Framework 4.8 integrato in Windows):

```powershell
# Compila TrasferisciOvunque.exe
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\compila.ps1

# Compila in %TEMP% ed esegue tutte le 24 prove automatiche isolate (compresi i self-test dentro l'exe: motore e finestra)
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\prove.ps1
```

Su GitHub Actions:
- [`.github/workflows/controlli.yml`](.github/workflows/controlli.yml) compila ed esegue `prove.ps1` su Windows a ogni modifica;
- [`.github/workflows/release.yml`](.github/workflows/release.yml) pubblica `TrasferisciOvunque.exe` con SHA-256 solo quando viene creato un tag `v*`.

<details>
<summary><strong>Struttura dei file nella repository</strong></summary>

| File | Contenuto |
| --- | --- |
| `src/HashEngine.cs` | Implementazione streaming `XXH64` (C# puro), `SHA-256` e gestione/verifica elenchi checksum |
| `src/Models.cs` | Modelli coda, stato file, configurazione e persistenza JSON retrocompatibile |
| `src/NativeStorage.cs` | API Win32 (percorsi lunghi `\\?\`, cluster reali, dischi, analisi piano, barra scura DWM, *Invia a*) |
| `src/TransferEngine.cs` | Motore copia multi-flusso, scrittura atomica `.part`, ripresa a metà file, pausa/riprendi, multi-destinazione, SPOSTA sicuro |
| `src/FragileEngine.cs` | Motore dedicato *Disco danneggiato* (timeout 30 s, `CancelSynchronousIo`, `danneggiati.txt`) |
| `src/MainWindow.xaml` | Interfaccia WPF moderna a 3 schede con grafico velocità live e master-detail file-per-file |
| `src/MainWindowController.cs` | Logica UI, coda, filtri, grafico real-time e scheda Verifica checksum |
| `src/Dialogs.cs` | Riepilogo prima di partire, browser cartelle, guida rapida, countdown e input |
| `src/IconGenerator.cs` | Generatore icona vettoriale multi-risoluzione (`.ico` / `.png`) |
| `src/Program.cs` | Entry point WPF, caricamento risorse e gestione argomenti |
| `compila.ps1` | Script di build a zero dipendenze con `csc.exe` (.NET 4.8) |
| `prove.ps1` | Suite di 24 prove automatiche isolate in `%TEMP%` (inclusi i self-test dentro l'exe: motore e finestra) |
| [`PROSSIMI_AGGIORNAMENTI.md`](PROSSIMI_AGGIORNAMENTI.md) | Piano dei prossimi aggiornamenti (idee in ordine di priorità, senza date) |
| `Trasferisci Ovunque.bat` | Launcher rapido per avviare `TrasferisciOvunque.exe` |
| `docs/` | Icona e schermate dell'interfaccia usate nel README |

</details>

---

## Licenza

Tutti i diritti sul codice sono riservati (solo uso personale o su autorizzazione).
