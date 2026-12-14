# Trasferisci Ovunque — Istruzioni per il progetto

Programma Windows in PowerShell 5.1 e WPF, con motore di analisi e copia in C# 5. Sposta file reali: la sicurezza viene prima di tutto.

## Prima di iniziare
- Spiega sempre modifiche e risultati in italiano chiaro e semplice.
- Leggi `README.md`, poi `git status` e gli ultimi commit prima di intervenire.
- Riusa ciò che esiste già prima di aggiungere pannelli, file o dipendenze.

## File principali
- `Trasferisci Ovunque.bat`: avvia l'app su Windows.
- `trasferisci_ovunque.ps1`: interfaccia grafica WPF, coda, riepilogo e browser cartelle.
- `motore.ps1`: motore C# 5 e funzioni PowerShell per analisi spazio, `robocopy`, verifica byte e modalità *Disco danneggiato*.
- `prove.ps1`: prove automatiche isolate in `%TEMP%`.
- `config.json`, `queue.json`, `danneggiati.txt` e `logs\` sono file locali generati a runtime e restano esclusi da Git (`.gitignore`).

## Regole tecniche
- Tutti i file `.ps1` vanno salvati in **UTF-8 con BOM e fine riga Windows (`CRLF`)**.
- Il codice deve funzionare su **Windows PowerShell 5.1** e con il compilatore **C# 5** usato da `Add-Type` (niente sintassi più recente).
- `robocopy` confronta anche i nomi corti 8.3 (es. `*.htm` può includere `.html`): per questo le esclusioni passano al motore i nomi esatti trovati durante l'analisi.

## Vincoli di sicurezza da non rompere
- Mai opzioni che eliminano file nella destinazione, come `/MIR` o `/PURGE`.
- **COPIA** resta la scelta predefinita.
- **SPOSTA** rimuove gli originali solo dopo aver riletto e confrontato byte per byte ogni file copiato; con un solo errore non elimina nulla.
- La modalità **Disco danneggiato** resta solo in COPIA, legge un file alla volta senza insistere sui file illeggibili.
- Un file copiato a metà non deve mai assumere il nome definitivo.

## Prove automatiche
- Esegui sempre le prove solo su cartelle finte temporanee in `%TEMP%`, mai su dati reali:
  ```powershell
  powershell -NoProfile -ExecutionPolicy Bypass -File prove.ps1
  ```
- Su GitHub Actions il workflow `.github/workflows/controlli.yml` esegue automaticamente `prove.ps1` su Windows a ogni `push` e `pull_request`.
