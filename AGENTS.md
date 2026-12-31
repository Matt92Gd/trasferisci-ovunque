# Trasferisci Ovunque — Istruzioni per il progetto

Programma Windows **v2** in C# 5 e WPF compilato in un unico `TrasferisciOvunque.exe` tramite `csc.exe` (.NET Framework 4.8 integrato in Windows, zero dipendenze). Sposta file reali: la sicurezza viene prima di tutto.

## Prima di iniziare
- Spiega sempre modifiche e risultati in italiano chiaro e semplice.
- Leggi `README.md`, poi `git status` e gli ultimi commit prima di intervenire.
- Riusa ciò che esiste già prima di aggiungere pannelli, file o dipendenze.

## File principali
- `src/`: codice C# 5 e XAML (`HashEngine.cs`, `Models.cs`, `NativeStorage.cs`, `TransferEngine.cs`, `FragileEngine.cs`, `MainWindow.xaml`, `MainWindowController.cs`, `Dialogs.cs`, `IconGenerator.cs`, `Program.cs`, `app.manifest`).
- `compila.ps1`: genera l'icona e compila `TrasferisciOvunque.exe` con `/warn:4`.
- `prove.ps1`: compila in `%TEMP%` ed esegue 24 prove automatiche isolate (compresi i self-test dentro l'`.exe` standalone: motore con `--self-test`; finestra vera fuori schermo con `--self-test-ui` (Interrompi e ripartenza), `--self-test-ui-many` (20.000 file, finestra che non si blocca) e `--self-test-ui-errore` (errore imprevisto)).
- `Trasferisci Ovunque.bat`: avvia `TrasferisciOvunque.exe` (o lo compila se assente).
- `config.json`, `queue.json`, `danneggiati.txt`, `logs\` e `TrasferisciOvunque.exe` sono locali ed esclusi da Git (`.gitignore`).

## Regole tecniche
- Tutti i file `.ps1` vanno salvati in **UTF-8 con BOM e fine riga Windows (`CRLF`)**.
- Il codice in `src/*.cs` deve compilare senza errori né warning (`/warn:4`) con il compilatore **C# 5** di `.NET Framework 4.8` (`csc.exe`).
- Mantieni sempre la compatibilità in lettura con `config.json`, `queue.json` e `danneggiati.txt`.

## Vincoli di sicurezza da non rompere
- **COPIA** resta la scelta predefinita; mai cancellare file preesistenti nella destinazione senza scelta esplicita nel riepilogo.
- **Scrittura atomica:** un file copiato a metà resta in `.trasf.part` e riceve il nome definitivo solo dopo copia (e verifica hash, quando attiva) riuscite.
- **SPOSTA** attiva sempre la verifica hash su disco per ogni file e rimuove gli originali solo con 0 errori su tutto il lavoro. Anche le copie che c'erano già (in qualsiasi destinazione, accettate per dimensione e data) vanno confrontate via hash con l'originale prima di toglierlo.
- **Interrompi** vale per il giro di coda in corso: `TransferEngine.ResetControls()` si chiama solo all'inizio di un giro (`RunQueueAsync`), mai dentro `ExecuteJob`, così un annullamento non va perso tra un lavoro e l'altro né resta acceso al giro dopo.
- **Tanti file:** niente lavoro che cresce col numero di file a ogni aggiornamento della finestra. Il conteggio dei file conclusi (`FilesDone`) si aggiorna a mano a mano, mai ricontando tutta la lista; il registro si allunga con `AppendText`, mai riscritto per intero; le liste si staccano (`ItemsSource = null`) mentre si riempiono. La prova 23 misura il blocco più lungo della finestra con 20.000 file.
- **Errori imprevisti:** il programma non deve chiudersi a metà di una copia. `TransferEngine.ExecuteJob` non lascia uscire eccezioni (il lavoro finisce come `ERRORE`), `RunQueueAsync` e la scheda Verifica rimettono a posto i pulsanti, `Program.InstallSafetyNet` ferma gli errori della finestra. I dettagli vanno in `logs\errore_*.txt` (`ErrorLog.Save`). Niente `async void` nuovi senza `try/catch`.
- La modalità **Disco danneggiato** resta solo in COPIA, legge un file alla volta senza insistere sui settori illeggibili e registra i file guasti in `danneggiati.txt`.
- Le notifiche `ntfy` contengono **solo conteggi numerici**, mai nomi di file o percorsi.

## Build e prove automatiche
Esegui sempre le prove solo su cartelle finte temporanee in `%TEMP%`, mai su dati reali:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\prove.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\compila.ps1
```

Su GitHub Actions:
- `.github/workflows/controlli.yml` esegue `prove.ps1` su Windows a ogni `push` e `pull_request`.
- `.github/workflows/release.yml` compila, testa e pubblica la Release con `TrasferisciOvunque.exe` e SHA-256 solo su tag `v*`.

## Prossimi aggiornamenti
- Il piano delle prossime versioni è in `PROSSIMI_AGGIORNAMENTI.md` (pubblico): leggilo prima di aggiungere funzioni e aggiornalo quando una voce è fatta.
- Sul PC di chi sviluppa può esserci anche `PIANO_INTERNO.md` (in `.gitignore`, mai su GitHub) con le prove a mano e le note di lavoro: se c'è, leggilo.
