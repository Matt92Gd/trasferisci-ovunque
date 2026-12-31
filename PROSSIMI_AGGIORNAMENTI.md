# Trasferisci Ovunque — Prossimi aggiornamenti

Idee in ordine di priorità, **senza date**: è un piano di lavoro, non una promessa.
Obiettivo: chiudere i limiti tecnici noti e aggiungere solo ciò che serve davvero, mantenendo l'app leggera, chiara e a zero dipendenze.

Regole per ogni tappa:
- una sola cosa rischiosa per versione;
- ogni voce ha un «finita quando» con una prova automatica che fallisce prima e passa dopo;
- prove solo su cartelle finte in `%TEMP%`, mai su dati veri.

---

## v2.1 — Sicurezza della copia

1. **Verifica reale fuori dalla memoria (`FILE_FLAG_NO_BUFFERING`)**
   - Rilettura della destinazione saltando la cache di Windows (buffer allineato a 4 KB, come in `FragileEngine.cs`), con ripiego automatico alla lettura normale dove non è supportata.
   - Il registro e il riepilogo dicono quale verifica è stata fatta: «reale» o «normale».
   - La finestra avvisa che su dischi lenti la copia verificata dura circa il doppio.
   - Sui dischi rimovibili, seconda passata di verifica a fine lavoro su tutti i file (smaschera le chiavette che sovrascrivono i file vecchi quando si riempiono).
   - **Finita quando:** una prova conferma che la rilettura usa la via senza cache e dà lo stesso risultato; una prova conferma il ripiego; il registro riporta il tipo di verifica; SPOSTA toglie gli originali solo dopo questa verifica.

2. **Analisi di conflitti e spazio su tutte le destinazioni**
   - `AnalyzePlan` controlla i file già presenti o diversi su ogni destinazione, non solo sulla prima.
   - Il Riepilogo mostra conflitti e spazio necessario per ogni disco.
   - Oggi con «Lascia» un file diverso nella 2ª destinazione non viene sovrascritto, ma il programma copia tutto e poi dà l'errore «file comparso a destinazione durante la copia»: va saltato prima, con il messaggio giusto.
   - **Finita quando:** una prova con un file diverso solo nella 2ª destinazione lo mostra nel Riepilogo e lo salta senza copiarlo; una prova con la 2ª destinazione troppo piena ferma il lavoro prima di iniziare.

3. **Due comodità nelle Impostazioni**
   - Pulsante «Prova notifica» accanto al campo `ntfy` (sempre solo numeri nel messaggio).
   - Riga per `danneggiati.txt`: quanti file illeggibili sono memorizzati, pulsanti «Apri» e «Svuota». «Svuota» chiede conferma e rinomina il file, non lo cancella.
   - **Finita quando:** una prova conferma che dopo «Svuota» esiste la copia rinominata e il conteggio torna a zero.

---

## v2.2 — Recupero parziale in «Disco danneggiato» (da solo)

- Spunta facoltativa, spenta di default: «Salva comunque i file parziali».
- Prima si copiano tutti i file sani; il recupero parziale è una seconda passata.
- Si scende a blocchi da 4 KB solo intorno alla zona rovinata; i blocchi illeggibili diventano zeri.
- Il file parziale ha un nome diverso (per esempio `.PARZIALE`), così non viene mai scambiato per «già presente» alla copia successiva.
- `file_da_recuperare_….txt` elenca per ogni file i buchi (posizione e lunghezza) e la percentuale salvata.
- Tetto di tempo per file, per non insistere per ore su un disco che sta morendo.
- Resta valido: da un disco danneggiato solo COPIA.
- **Finita quando:** con un guasto finto (`FragileEngine.Guasti`) a metà di un file, la prova trova il file `.PARZIALE` con zeri solo nel blocco rovinato, il resto identico all'originale e l'elenco dei buchi corretto; una seconda copia non lo considera «già presente»; il tetto di tempo interrompe il tentativo.

---

## v2.3 — Riga di comando per copie automatiche

- Parametri puliti (per esempio `--copy`, `--verify`, `--manifest`) con lo stesso `.exe`, per l'Utilità di pianificazione di Windows (copia notturna su un NAS).
- Nessuna finestra e nessuna domanda: tutto in un file di registro.
- Codici di uscita: 0 tutto bene, 1 con avvisi, 2 con errori.
- SPOSTA solo con un parametro esplicito; mai di default.
- **Finita quando:** le prove lanciano l'exe con i parametri e controllano codice di uscita, file copiati e registro nei casi buono, con avvisi e con errore.

---

## Forse, più avanti (non pianificato)

- **winget:** installazione e aggiornamento con un comando. Va rifatto a ogni versione.
- **Menu tasto destro:** su Windows 11 finirebbe sotto «Mostra altre opzioni», dove c'è già «Invia a». Guadagno piccolo.
- **Più flussi per file piccoli:** solo se una misura con 100.000 file dimostra che serve. L'aggiornamento della finestra è già stato sistemato nella 2.0.1 (50.000 file: blocco più lungo 0,6 secondi).

---

## Cosa NON conviene fare

- **Niente copia dei permessi NTFS/ACL:** su chiavette e NAS non servono e possono rendere i file inaccessibili.
- **Niente app mobile né P2P stile LocalSend:** LocalSend esiste già; i due programmi sono complementari.
- **Niente versione Linux/macOS:** la forza è un `.exe` Windows nativo da circa 300 KB senza installazioni.
- **Niente sostituzione di `Ctrl+C / Ctrl+V` di Esplora File:** è la fonte più comune di blocchi dopo gli aggiornamenti di Windows.
