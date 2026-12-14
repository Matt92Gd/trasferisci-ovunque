<h1 align="center">Trasferisci Ovunque</h1>

<p align="center">
  <strong>Copia e sposta file o cartelle su Windows tra dischi, USB e rete</strong><br>
  Nessun percorso fisso, riepilogo chiaro prima di iniziare, controllo completo su <strong>SPOSTA</strong> e modalità dedicata per salvare dati da dischi danneggiati.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Windows-10%20%2F%2011-0ea5e9?style=flat-square" alt="Windows 10/11">
  <img src="https://img.shields.io/badge/PowerShell-5.1%20%2B%20WPF-2563eb?style=flat-square" alt="PowerShell 5.1 e WPF">
  <img src="https://img.shields.io/badge/Dipendenze-Zero-10b981?style=flat-square" alt="Zero dipendenze esterne">
  <img src="https://img.shields.io/badge/Prove%20offline-12%20superate-22c55e?style=flat-square" alt="12 prove offline superate">
</p>

<p align="center">
  <a href="#-come-si-usa"><strong>Come si usa</strong></a>
  &nbsp;·&nbsp;
  <a href="#-anteprima">Anteprima</a>
  &nbsp;·&nbsp;
  <a href="#-funzioni-principali">Funzioni</a>
  &nbsp;·&nbsp;
  <a href="#-dati-e-privacy">Dati e privacy</a>
  &nbsp;·&nbsp;
  <a href="#-sviluppo-e-prove">Sviluppo e prove</a>
</p>

---

## 📸 Anteprima

<p align="center">
  <img src="docs/screenshot-finestra.png" width="100%" alt="Finestra principale di Trasferisci Ovunque con dischi collegati, opzioni, coda e barre di avanzamento">
</p>
<p align="center">
  <sub><b>Finestra principale</b> — Dischi collegati in alto, trascinamento origini, preferiti rapidi, coda trasferimenti e scelta azione/velocità.</sub>
</p>

<p align="center">
  <img src="docs/screenshot-riepilogo.png" width="80%" alt="Finestra Riepilogo prima di partire con controllo spazio libero e gestione file diversi">
</p>
<p align="center">
  <sub><b>Riepilogo prima di partire</b> — Controlla spazio necessario, esclusioni e file già presenti ma diversi prima di toccare un solo byte.</sub>
</p>

---

## 📥 Come si usa

1. Scarica o clona la cartella e fai doppio clic su **`Trasferisci Ovunque.bat`**.
2. Trascina nella finestra i file o le cartelle da trasferire (oppure usa **Cartella** / **File**).
3. Scegli la destinazione: fai clic su un disco in alto, un preferito, oppure **Scegli cartella** (supporta dischi interni, USB, dischi di rete e percorsi `\\server\cartella`).
4. Premi **Avvia subito** (o aggiungi più lavori con **Aggiungi alla coda** → **AVVIA CODA**): compare sempre il riepilogo con numero di file, peso e spazio libero.

> [!NOTE]
> - **Requisiti:** solo Windows 10 o Windows 11 (usa Windows PowerShell 5.1, WPF e `robocopy` già integrati nel sistema: non serve installare nulla).
> - **Nessuna sorpresa:** finché non premi **Parti** dentro al riepilogo, non viene copiato né cancellato alcun file. Puoi anche usare **Simula (a vuoto)** per controllare cosa accadrebbe senza toccare i dischi.

---

## ✨ Funzioni principali

### 🛡️ Garanzie di sicurezza
- **COPIA è la scelta predefinita:** gli originali restano sempre intatti al loro posto.
- **SPOSTA con verifica byte per byte:** prima copia tutto, poi rilegge e confronta ogni singolo file e toglie gli originali **solo** se tutto coincide al 100%; con un solo errore non elimina nulla (gli originali rimossi con SPOSTA non passano dal Cestino).
- **Nessuna cancellazione nella destinazione:** non usa opzioni distruttive (`/MIR`, `/PURGE`, `/MOV`); toglie solo i propri avanzi interrotti a metà e non sovrascrive i file diversi senza il tuo ok nel riepilogo.
- **Spazio insufficiente bloccato:** se nella destinazione non c'è abbastanza spazio libero, il pulsante di avvio resta bloccato.

### 🚫 Escludere file o cartelle
- **Filtro rapido per nomi e pattern:** scrivi nella casella **Escludi** i nomi da saltare separati da `;` (es. `*.tmp; node_modules; Thumbs.db`), usando `*` per qualsiasi testo senza inserire percorsi.
- **Comportamento sicuro e trasparente:** si applica alle cartelle trasferite (non ai file scelti singolarmente uno a uno); il riepilogo mostra quanti file/cartelle restano fuori e con **SPOSTA** gli elementi esclusi restano nell'origine. La casella riparte vuota a ogni apertura per evitare esclusioni accidentali.

### 🛟 Salvare file da un disco danneggiato
- **Modalità Disco danneggiato (solo COPIA):** legge un file alla volta con C# dedicati invece di `robocopy`, senza insistere sui settori illeggibili.
- **Tollerante a blocchi e riavvii:** rinuncia al singolo file se il disco non risponde per 30 secondi; se il disco si blocca del tutto si ferma per farti ricollegare l'USB e ripartire da **AVVIA CODA** saltando il file incriminato anche dopo un riavvio del PC.
- **Elenco per il recupero:** ricorda i file illeggibili in `danneggiati.txt` (puoi forzare un nuovo tentativo con **Riprova** nel riepilogo), non assegna mai il nome definitivo a un file incompleto e salva in **Apri cartella Log** il file `file_da_recuperare_….txt`.

### ⚡ Velocità, coda e comodità
- **Quattro velocità:** **Delicata** (rallenta per non saturare dischi condivisi o rete), **Normale** (un file alla volta, ideale per video), **Veloce** (8 file in parallelo per foto e piccoli file) e **Disco danneggiato**.
- **Ripresa automatica:** se interrompi (pulsante, PC spento o cavo staccato), riapri l'app e premi **AVVIA CODA** per riprendere da dove era rimasta.
- **Opzioni di fine lavoro:** tiene sveglio il PC durante la coda, può emettere un suono, inviare una notifica numerica opzionale via `ntfy` al telefono (senza mai includere nomi di file) e sospendere o spegnere il PC dopo 60 secondi di conto alla rovescia annullabile.

---

## 🔒 Dati e privacy

- **Cartella Log e resoconti:** premendo **Apri cartella Log** trovi `resoconto_….txt` (spiegazione leggibile in italiano di ogni lavoro) e `robocopy_….log` (dettaglio tecnico), salvati in `logs\` nella cartella del programma.
- **Stato locale escluso da Git:** preferiti (`config.json`), coda (`queue.json`), file illeggibili (`danneggiati.txt`) e `logs\` restano solo in locale sul PC. Se copi la stessa cartella di Trasferisci Ovunque mentre il programma è aperto, coda e log restano esclusi perché in uso.
- **Zero telemetria:** l'app non invia nulla online; contatta la rete solo se scegli un percorso `\\server\cartella` o se attivi manualmente la notifica numerica `ntfy.sh`.

---

## 🔧 Sviluppo e prove

Per eseguire le **prove automatiche offline** (codifica UTF-8 BOM/CRLF, sintassi PowerShell 5.1 e C# 5, controlli sicurezza su argomenti robocopy e `Test-Coppia`, esclusioni, SPOSTA sicuro, Disco danneggiato simulato, salvataggio coda e ripresa parziali in cartelle temporanee `%TEMP%`):

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File prove.ps1
```

Su GitHub Actions, [`.github/workflows/controlli.yml`](.github/workflows/controlli.yml) esegue automaticamente `prove.ps1` su Windows a ogni modifica.

<details>
<summary><strong>Struttura dei file nella repository</strong></summary>

| File | Contenuto |
| --- | --- |
| `Trasferisci Ovunque.bat` | Launcher rapido per aprire la finestra su Windows |
| `trasferisci_ovunque.ps1` | Interfaccia grafica WPF, coda, riepilogo, browser cartelle e dialogo guida |
| `motore.ps1` | Motore C# 5 / PowerShell per analisi spazio, robocopy, verifica byte e modalità Disco danneggiato |
| `prove.ps1` | Suite di prove automatiche isolate su cartelle temporanee |
| `.github/workflows/controlli.yml` | Controllo automatico su GitHub (`prove.ps1`) |
| `AGENTS.md` | Regole tecniche (UTF-8 con BOM + CRLF sui `.ps1`, vincoli di sicurezza) |
| `docs/` | Schermate dell'interfaccia usate nel README |

</details>

---

## Licenza

Tutti i diritti sul codice sono riservati (solo uso personale o su autorizzazione).
