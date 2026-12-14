# ==============================================================================
#  TRASFERISCI OVUNQUE - prove automatiche (solo cartelle finte in %TEMP%)
#  Compatibile con Windows PowerShell 5.1. Non tocca dischi reali ne' dati utente.
# ==============================================================================
$ErrorActionPreference = 'Stop'

$script:Cartella = $PSScriptRoot
$script:Fallite = 0
$script:Passate = 0

function Invoke-Prova {
    param([string]$Nome, [scriptblock]$Blocco)
    try {
        & $Blocco
        Write-Host "[OK]      $Nome" -ForegroundColor Green
        $script:Passate++
    }
    catch {
        Write-Host "[FALLITA] $Nome -> $($_.Exception.Message)" -ForegroundColor Red
        $script:Fallite++
    }
}

function Assert-Vero {
    param([bool]$Condizione, [string]$Messaggio)
    if (-not $Condizione) { throw $Messaggio }
}

function Assert-StessiByte {
    param([string]$FileA, [string]$FileB)
    Assert-Vero (Test-Path -LiteralPath $FileA -PathType Leaf) "Manca file: $FileA"
    Assert-Vero (Test-Path -LiteralPath $FileB -PathType Leaf) "Manca file: $FileB"
    $a = [System.IO.File]::ReadAllBytes($FileA)
    $b = [System.IO.File]::ReadAllBytes($FileB)
    Assert-Vero ($a.Length -eq $b.Length) "Dimensione diversa ($($a.Length) vs $($b.Length)): $FileA vs $FileB"
    for ($i = 0; $i -lt $a.Length; $i++) {
        if ($a[$i] -ne $b[$i]) { throw "Contenuto diverso al byte $i`: $FileA vs $FileB" }
    }
}

function New-SyncProva {
    $s = [hashtable]::Synchronized(@{})
    $s.CancelRequested = $false
    $s.CurrentProcess = $null
    $s.TransferredBytes = [long]0
    $s.TotalBytes = [long]0
    $s.Prog = New-Object Trasf.Avanzamento
    $s.InControllo = $false
    $s.CurrentFileName = ''
    $s.Finito = $false
    $s.Indice = 0
    $s.Esiti = @()
    $s.JobBase = [long]0
    $s.JobPeso = [long]0
    $s.Durata = ''
    $s.ConFinestra = $false
    $s.ChiediSalva = $false
    return $s
}

$radice = Join-Path ([System.IO.Path]::GetTempPath()) ("trasf_prove_" + [guid]::NewGuid().ToString('N'))
[void][System.IO.Directory]::CreateDirectory($radice)

try {
    # 1. Codifica UTF-8 con BOM + fine riga Windows (CRLF)
    Invoke-Prova '1. Codifica UTF-8 con BOM e CRLF sui file .ps1' {
        foreach ($nome in 'motore.ps1', 'trasferisci_ovunque.ps1', 'prove.ps1') {
            $p = Join-Path $script:Cartella $nome
            $b = [System.IO.File]::ReadAllBytes($p)
            $bom = ($b.Length -ge 3 -and $b[0] -eq 0xEF -and $b[1] -eq 0xBB -and $b[2] -eq 0xBF)
            Assert-Vero $bom "$nome non ha UTF-8 BOM"
            $txt = [System.IO.File]::ReadAllText($p, [System.Text.Encoding]::UTF8)
            $lf = [regex]::Matches($txt, '(?<!\r)\n').Count
            Assert-Vero ($lf -eq 0) "$nome contiene $lf fine riga LF senza CR"
        }
    }

    # 2. Sintassi PowerShell 5.1
    Invoke-Prova '2. Sintassi PowerShell 5.1 senza errori' {
        foreach ($nome in 'motore.ps1', 'trasferisci_ovunque.ps1', 'prove.ps1') {
            $p = Join-Path $script:Cartella $nome
            $tok = $null; $err = $null
            [void][System.Management.Automation.Language.Parser]::ParseFile($p, [ref]$tok, [ref]$err)
            Assert-Vero ($err.Count -eq 0) "$nome ha $($err.Count) errori di sintassi: $($err[0].Message)"
        }
    }

    # 3. Caricamento motore C# 5 e controllo statico opzioni robocopy
    $motoreErr = ''
    try {
        . (Join-Path $script:Cartella 'motore.ps1')
    }
    catch {
        $motoreErr = $_.Exception.Message
    }

    Invoke-Prova '3. Caricamento motore C# e sicurezza argomenti robocopy' {
        Assert-Vero ($motoreErr -eq '') "Errore caricamento motore.ps1: $motoreErr"
        Assert-Vero ($null -ne ('Trasf.Motore' -as [type])) 'Tipo Trasf.Motore non caricato'
        Assert-Vero ($null -ne ('Trasf.Fragile' -as [type])) 'Tipo Trasf.Fragile non caricato'

        $pVuoto = New-Object Trasf.Piano
        foreach ($op in 'COPY', 'MOVE') {
            $jF = New-Lavoro -Kind 'Folder' -SourcePath "$radice\f_src" -DestPath "$radice\f_dst" -OpMode $op -SpeedMode 'NORMAL'
            $argsF = Build-RobocopyArgs -Job $jF -LogFile "$radice\r.log" -Piano $pVuoto
            $jN = New-Lavoro -Kind 'Files' -SourcePath "$radice\f_src" -FileNames @('a.txt') -DestPath "$radice\f_dst" -OpMode $op -SpeedMode 'NORMAL'
            $argsN = Build-RobocopyArgs -Job $jN -Nomi @('a.txt') -LogFile "$radice\r.log" -Piano $pVuoto
            foreach ($lista in @($argsF, $argsN)) {
                foreach ($vietato in '/MIR', '/PURGE', '/MOV', '/MOVE') {
                    Assert-Vero ($lista -notcontains $vietato) "Trovata opzione vietata $vietato con OpMode=$op"
                }
            }
        }
    }

    # 4. Controlli di sicurezza Test-Coppia
    Invoke-Prova '4. Controlli sicurezza Test-Coppia' {
        $src4 = Join-Path $radice 't4_src'
        $sub4 = Join-Path $src4 'sotto'
        $dst4 = Join-Path $radice 't4_dst'
        [void][System.IO.Directory]::CreateDirectory($sub4)
        [void][System.IO.Directory]::CreateDirectory($dst4)

        $m1 = Test-Coppia -Src $src4 -Dst $src4 -OpMode 'COPY' -SoloFile $false
        Assert-Vero ($m1 -ne '') 'Stessa cartella doveva essere rifiutata'

        $m2 = Test-Coppia -Src $src4 -Dst $sub4 -OpMode 'COPY' -SoloFile $false
        Assert-Vero ($m2 -ne '') 'Destinazione dentro origine doveva essere rifiutata'

        $m3 = Test-Coppia -Src 'C:\' -Dst $dst4 -OpMode 'MOVE' -SoloFile $false
        Assert-Vero ($m3 -ne '') 'MOVE su radice C:\ doveva essere rifiutato'

        $m4 = Test-Coppia -Src $script:Cartella -Dst $dst4 -OpMode 'MOVE' -SoloFile $false
        Assert-Vero ($m4 -ne '') 'MOVE sulla cartella del programma doveva essere rifiutato'
    }

    # 5. COPIA normale e protezione file diversi (LASCIA)
    Invoke-Prova '5. COPIA normale e protezione file diversi (LASCIA)' {
        $src = Join-Path $radice 't5\src'
        $dst = Join-Path $radice 't5\dst'
        [void][System.IO.Directory]::CreateDirectory((Join-Path $src 'sub'))
        [void][System.IO.Directory]::CreateDirectory($dst)
        [System.IO.File]::WriteAllText((Join-Path $src 'nuovo.txt'), 'contenuto-nuovo', [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText((Join-Path $src 'sub\altro.txt'), 'contenuto-sub', [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText((Join-Path $src 'conflitto.txt'), 'nuovo-origine', [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText((Join-Path $dst 'conflitto.txt'), 'vecchio-destinazione', [System.Text.Encoding]::UTF8)

        $sync = New-SyncProva
        $job = New-Lavoro -Kind 'Folder' -SourcePath $src -DestPath $dst -OpMode 'COPY' -SpeedMode 'NORMAL'
        $job.Conflitti = 'LASCIA'
        $piano = [Trasf.Motore]::Analizza($src, $dst, $null, $null, $null, $sync.Prog)
        $res = Invoke-Trasferimento -Job $job -Piano $piano -Sync $sync -LogFile "$radice\t5\robo.log" -ReportFile "$radice\t5\resoconto.txt"

        Assert-Vero ($res.Esito -eq 'AVVISI') "Esito atteso AVVISI, ottenuto $($res.Esito) ($($res.Testo))"
        Assert-StessiByte (Join-Path $src 'nuovo.txt') (Join-Path $dst 'nuovo.txt')
        Assert-StessiByte (Join-Path $src 'sub\altro.txt') (Join-Path $dst 'sub\altro.txt')
        $testoConflitto = [System.IO.File]::ReadAllText((Join-Path $dst 'conflitto.txt'), [System.Text.Encoding]::UTF8)
        Assert-Vero ($testoConflitto -eq 'vecchio-destinazione') "Il file diverso in destinazione e' stato sovrascritto: $testoConflitto"
        foreach ($f in 'nuovo.txt', 'sub\altro.txt', 'conflitto.txt') {
            Assert-Vero (Test-Path -LiteralPath (Join-Path $src $f) -PathType Leaf) "File origine mancante dopo COPIA: $f"
        }
    }

    # 6. Esclusioni (compreso caso *.htm vs .html)
    Invoke-Prova '6. Esclusioni esatte (*.htm non esclude .html)' {
        $src = Join-Path $radice 't6\src'
        $dst = Join-Path $radice 't6\dst'
        [void][System.IO.Directory]::CreateDirectory((Join-Path $src 'node_modules'))
        [System.IO.File]::WriteAllText((Join-Path $src 'pagina.html'), '<html>ok</html>', [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText((Join-Path $src 'vecchio.htm'), '<html>no</html>', [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText((Join-Path $src 'appunti.tmp'), 'tmp', [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText((Join-Path $src 'buono.txt'), 'buono', [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText((Join-Path $src 'node_modules\lib.js'), 'js', [System.Text.Encoding]::UTF8)

        $escl = ConvertTo-Esclusioni '*.htm; *.tmp; node_modules'
        Assert-Vero ($escl.Errore -eq '') "Errore esclusioni inatteso: $($escl.Errore)"
        $sync = New-SyncProva
        $job = New-Lavoro -Kind 'Folder' -SourcePath $src -DestPath $dst -OpMode 'COPY' -SpeedMode 'NORMAL' -Escludi $escl.Nomi
        $piano = [Trasf.Motore]::Analizza($src, $dst, $null, $null, $escl.Nomi, $sync.Prog)
        $res = Invoke-Trasferimento -Job $job -Piano $piano -Sync $sync -LogFile "$radice\t6\robo.log" -ReportFile "$radice\t6\resoconto.txt"

        Assert-Vero ($res.Esito -eq 'OK') "Esito atteso OK, ottenuto $($res.Esito) ($($res.Testo))"
        Assert-StessiByte (Join-Path $src 'pagina.html') (Join-Path $dst 'pagina.html')
        Assert-StessiByte (Join-Path $src 'buono.txt') (Join-Path $dst 'buono.txt')
        Assert-Vero (-not (Test-Path -LiteralPath (Join-Path $dst 'vecchio.htm'))) 'vecchio.htm doveva essere escluso'
        Assert-Vero (-not (Test-Path -LiteralPath (Join-Path $dst 'appunti.tmp'))) 'appunti.tmp doveva essere escluso'
        Assert-Vero (-not (Test-Path -LiteralPath (Join-Path $dst 'node_modules'))) 'node_modules doveva essere esclusa'
    }

    # 7. SPOSTA sicuro (caso riuscito)
    Invoke-Prova '7. SPOSTA sicuro riuscito (copia, verifica e rimozione originali)' {
        $src = Join-Path $radice 't7\src'
        $dst = Join-Path $radice 't7\dst'
        [void][System.IO.Directory]::CreateDirectory((Join-Path $src 'sub'))
        $b1 = New-Object byte[] 4096
        $b2 = New-Object byte[] 8192
        (New-Object System.Random 11).NextBytes($b1)
        (New-Object System.Random 22).NextBytes($b2)
        [System.IO.File]::WriteAllBytes((Join-Path $src 'uno.bin'), $b1)
        [System.IO.File]::WriteAllBytes((Join-Path $src 'sub\due.bin'), $b2)

        $rif1 = Join-Path $radice 't7\rif_uno.bin'
        $rif2 = Join-Path $radice 't7\rif_due.bin'
        [System.IO.File]::WriteAllBytes($rif1, $b1)
        [System.IO.File]::WriteAllBytes($rif2, $b2)

        $sync = New-SyncProva
        $job = New-Lavoro -Kind 'Folder' -SourcePath $src -DestPath $dst -OpMode 'MOVE' -SpeedMode 'NORMAL' -Completo $true
        $piano = [Trasf.Motore]::Analizza($src, $dst, $null, $null, $null, $sync.Prog)
        $res = Invoke-Trasferimento -Job $job -Piano $piano -Sync $sync -LogFile "$radice\t7\robo.log" -ReportFile "$radice\t7\resoconto.txt"

        Assert-Vero ($res.Esito -eq 'OK') "Esito atteso OK, ottenuto $($res.Esito) ($($res.Testo))"
        Assert-StessiByte $rif1 (Join-Path $dst 'uno.bin')
        Assert-StessiByte $rif2 (Join-Path $dst 'sub\due.bin')
        Assert-Vero (-not (Test-Path -LiteralPath $src)) "La cartella origine doveva essere tolta dopo SPOSTA riuscito: $src"
    }

    # 8. SPOSTA sicuro con errore (nessun originale tolto)
    Invoke-Prova '8. SPOSTA sicuro con errore non toglie alcun originale' {
        $src = Join-Path $radice 't8\src'
        $dst = Join-Path $radice 't8\dst'
        [void][System.IO.Directory]::CreateDirectory($src)
        [void][System.IO.Directory]::CreateDirectory((Join-Path $dst 'bloccato.txt'))
        [System.IO.File]::WriteAllText((Join-Path $src 'ok.txt'), 'file-ok', [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText((Join-Path $src 'bloccato.txt'), 'file-bloccato', [System.Text.Encoding]::UTF8)

        $sync = New-SyncProva
        $job = New-Lavoro -Kind 'Folder' -SourcePath $src -DestPath $dst -OpMode 'MOVE' -SpeedMode 'NORMAL' -Completo $true
        $job.Conflitti = 'SOSTITUISCI'
        $piano = [Trasf.Motore]::Analizza($src, $dst, $null, $null, $null, $sync.Prog)
        $res = Invoke-Trasferimento -Job $job -Piano $piano -Sync $sync -LogFile "$radice\t8\robo.log" -ReportFile "$radice\t8\resoconto.txt"

        Assert-Vero ($res.Esito -eq 'ERRORE') "Esito atteso ERRORE, ottenuto $($res.Esito) ($($res.Testo))"
        Assert-Vero (Test-Path -LiteralPath (Join-Path $src 'ok.txt') -PathType Leaf) 'ok.txt doveva restare in origine'
        Assert-Vero (Test-Path -LiteralPath (Join-Path $src 'bloccato.txt') -PathType Leaf) 'bloccato.txt doveva restare in origine'
    }

    # 9. Modalita' Disco danneggiato (DAMAGED)
    Invoke-Prova '9. Modalita Disco danneggiato (solo COPIA, salta illeggibili, nessun avanzo)' {
        $t9 = Join-Path $radice 't9'
        $src = Join-Path $t9 'src'
        $dst = Join-Path $t9 'dst'
        $logs = Join-Path $t9 'logs'
        [void][System.IO.Directory]::CreateDirectory($src)
        [void][System.IO.Directory]::CreateDirectory($dst)
        [void][System.IO.Directory]::CreateDirectory($logs)

        $script:TestRegistroDanni = Join-Path $t9 'danneggiati_test.txt'
        function script:Get-RegistroDanni { $script:TestRegistroDanni }

        $bSano = New-Object byte[] 614400
        $bRotto = New-Object byte[] 614400
        (New-Object System.Random 33).NextBytes($bSano)
        (New-Object System.Random 44).NextBytes($bRotto)
        [System.IO.File]::WriteAllBytes((Join-Path $src 'sano.bin'), $bSano)
        [System.IO.File]::WriteAllBytes((Join-Path $src 'rotto.bin'), $bRotto)

        # Verifica prima che MOVE + DAMAGED venga rifiutato
        $syncMove = New-SyncProva
        $jobMove = New-Lavoro -Kind 'Folder' -SourcePath $src -DestPath $dst -OpMode 'MOVE' -SpeedMode 'DAMAGED'
        $pianoMove = [Trasf.Motore]::Analizza($src, $dst, $null, $null, $null, $syncMove.Prog)
        $resMove = Invoke-Trasferimento -Job $jobMove -Piano $pianoMove -Sync $syncMove -LogFile "$logs\robo_move.log" -ReportFile "$logs\resoconto_move.txt"
        Assert-Vero ($resMove.Esito -eq 'ERRORE') "MOVE + DAMAGED doveva restituire ERRORE, ottenuto $($resMove.Esito)"
        Assert-Vero ($jobMove.Stato -eq 'Errore: solo COPIA') "Stato inatteso per MOVE + DAMAGED: $($jobMove.Stato)"

        # Poi esegue COPIA + DAMAGED con guasto simulato su rotto.bin (errore 23 = settore rovinato)
        $g = New-Object 'System.Collections.Generic.Dictionary[string,int]'
        $g['rotto.bin'] = 23
        [Trasf.Fragile]::Guasti = $g
        try {
            $sync = New-SyncProva
            $job = New-Lavoro -Kind 'Folder' -SourcePath $src -DestPath $dst -OpMode 'COPY' -SpeedMode 'DAMAGED'
            $piano = [Trasf.Motore]::Analizza($src, $dst, $null, $null, $null, $sync.Prog)
            $res = Invoke-Trasferimento -Job $job -Piano $piano -Sync $sync -LogFile "$logs\robo.log" -ReportFile "$logs\resoconto_test.txt"
        }
        finally {
            [Trasf.Fragile]::Guasti = $null
        }

        Assert-Vero ($res.Esito -eq 'AVVISI') "Esito atteso AVVISI, ottenuto $($res.Esito) ($($res.Testo))"
        Assert-StessiByte (Join-Path $src 'sano.bin') (Join-Path $dst 'sano.bin')
        Assert-Vero (-not (Test-Path -LiteralPath (Join-Path $dst 'rotto.bin'))) 'rotto.bin non doveva restare in dst'
        $avanzi = @(Get-ChildItem -LiteralPath $dst -Filter '~trasf_*.~incompleto' -Force -ErrorAction SilentlyContinue)
        Assert-Vero ($avanzi.Count -eq 0) "Trovati file temporanei incompleti in dst: $($avanzi.Count)"
        Assert-Vero (Test-Path -LiteralPath $script:TestRegistroDanni -PathType Leaf) 'Manca il registro danni temporaneo'
        $regTxt = [System.IO.File]::ReadAllText($script:TestRegistroDanni, [System.Text.Encoding]::UTF8)
        Assert-Vero ($regTxt -match 'ROTTO\t' -and $regTxt -match 'rotto\.bin') 'Registro danni non contiene ROTTO e rotto.bin'
        $recFile = Join-Path $logs 'file_da_recuperare_test.txt'
        Assert-Vero (Test-Path -LiteralPath $recFile -PathType Leaf) "Manca l'elenco dei file da recuperare: $recFile"
        $recTxt = [System.IO.File]::ReadAllText($recFile, [System.Text.Encoding]::UTF8)
        Assert-Vero ($recTxt -match 'rotto\.bin') 'Elenco da recuperare non contiene rotto.bin'
    }

    # 10. Coda su disco (Save-QueueState / Load-QueueState)
    Invoke-Prova '10. Salvataggio e ripristino coda su disco (forza COPY su DAMAGED)' {
        $qPath = Join-Path $radice 'queue_test.json'
        $j1 = New-Lavoro -Kind 'Folder' -SourcePath "$radice\q_src1" -DestPath "$radice\q_dst1" -OpMode 'COPY' -SpeedMode 'NORMAL'
        $j2 = New-Lavoro -Kind 'Folder' -SourcePath "$radice\q_src2" -DestPath "$radice\q_dst2" -OpMode 'MOVE' -SpeedMode 'DAMAGED'

        Save-QueueState -QueueItems @($j1, $j2) -QueuePath $qPath
        Assert-Vero (Test-Path -LiteralPath $qPath -PathType Leaf) 'queue_test.json non creato'
        $caricati = @(Load-QueueState -QueuePath $qPath)
        Assert-Vero ($caricati.Count -eq 2) "Attesi 2 elementi, caricati $($caricati.Count)"
        Assert-Vero ($caricati[0].OpMode -eq 'COPY') 'Primo elemento deve essere COPY'
        Assert-Vero ($caricati[1].SpeedMode -eq 'DAMAGED') 'Secondo elemento deve mantenere SpeedMode=DAMAGED'
        Assert-Vero ($caricati[1].OpMode -eq 'COPY') 'Secondo elemento con DAMAGED doveva essere forzato a COPY'
    }

    # 11. Ripresa dopo copia interrotta (riconoscimento parziali Finestre)
    Invoke-Prova '11. Ripresa dopo copia interrotta (parziali nostri rifatti, altri diversi intatti)' {
        $t11 = Join-Path $radice 't11'
        $src = Join-Path $t11 'src'
        $dst = Join-Path $t11 'dst'
        [void][System.IO.Directory]::CreateDirectory($src)
        [void][System.IO.Directory]::CreateDirectory($dst)

        $bGrande = New-Object byte[] 16384
        (New-Object System.Random 55).NextBytes($bGrande)
        [System.IO.File]::WriteAllBytes((Join-Path $src 'grande.bin'), $bGrande)
        [System.IO.File]::WriteAllText((Join-Path $src 'altro.txt'), 'altro-origine', [System.Text.Encoding]::UTF8)

        $oraUtc = [datetime]::UtcNow
        $t0 = $oraUtc.AddSeconds(-30).Ticks
        $t1 = $oraUtc.AddSeconds(-5).Ticks
        $finestre = [string[]]@("$t0|$t1")

        $dstGrande = Join-Path $dst 'grande.bin'
        $bTronco = New-Object byte[] 4096
        [System.Array]::Copy($bGrande, 0, $bTronco, 0, 4096)
        [System.IO.File]::WriteAllBytes($dstGrande, $bTronco)
        $dtFin = New-Object System.DateTime(($t0 + 10 * [TimeSpan]::TicksPerSecond), [System.DateTimeKind]::Utc)
        [System.IO.File]::SetCreationTimeUtc($dstGrande, $dtFin)
        [System.IO.File]::SetLastWriteTimeUtc($dstGrande, $dtFin)

        $dstAltro = Join-Path $dst 'altro.txt'
        [System.IO.File]::WriteAllText($dstAltro, 'altro-destinazione-vecchio', [System.Text.Encoding]::UTF8)
        $dtVecchio = $oraUtc.AddHours(-1)
        [System.IO.File]::SetCreationTimeUtc($dstAltro, $dtVecchio)
        [System.IO.File]::SetLastWriteTimeUtc($dstAltro, $dtVecchio)

        $sync = New-SyncProva
        $job = New-Lavoro -Kind 'Folder' -SourcePath $src -DestPath $dst -OpMode 'COPY' -SpeedMode 'NORMAL'
        $job.Conflitti = 'LASCIA'
        $job.Finestre = $finestre
        $piano = [Trasf.Motore]::Analizza($src, $dst, $null, $finestre, $null, $sync.Prog)

        $vGrande = $piano.Voci | Where-Object { $_.Rel -eq 'grande.bin' } | Select-Object -First 1
        $vAltro = $piano.Voci | Where-Object { $_.Rel -eq 'altro.txt' } | Select-Object -First 1
        Assert-Vero ($null -ne $vGrande -and $vGrande.Stato -eq [Trasf.Stato]::Nuovo -and $vGrande.Parziale) 'grande.bin doveva risultare Nuovo + Parziale'
        Assert-Vero ($null -ne $vAltro -and $vAltro.Stato -eq [Trasf.Stato]::Diverso -and (-not $vAltro.Parziale)) 'altro.txt doveva risultare Diverso non parziale'

        $res = Invoke-Trasferimento -Job $job -Piano $piano -Sync $sync -LogFile "$t11\robo.log" -ReportFile "$t11\resoconto.txt"
        Assert-Vero ($res.Esito -eq 'AVVISI') "Esito atteso AVVISI, ottenuto $($res.Esito) ($($res.Testo))"
        Assert-StessiByte (Join-Path $src 'grande.bin') $dstGrande
        $txtAltro = [System.IO.File]::ReadAllText($dstAltro, [System.Text.Encoding]::UTF8)
        Assert-Vero ($txtAltro -eq 'altro-destinazione-vecchio') "altro.txt non doveva essere sostituito: $txtAltro"
    }

    # 12. Copia file singoli (Kind = Files) con SOSTITUISCI
    Invoke-Prova '12. Copia file singoli (Kind=Files) con SOSTITUISCI' {
        $t12 = Join-Path $radice 't12'
        $src = Join-Path $t12 'src'
        $dst = Join-Path $t12 'dst'
        [void][System.IO.Directory]::CreateDirectory($src)
        [void][System.IO.Directory]::CreateDirectory($dst)
        [System.IO.File]::WriteAllText((Join-Path $src 'uno.txt'), 'uno-contenuto', [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText((Join-Path $src 'due.txt'), 'due-nuovo', [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText((Join-Path $src 'escluso.txt'), 'non-copiare', [System.Text.Encoding]::UTF8)

        $dstDue = Join-Path $dst 'due.txt'
        [System.IO.File]::WriteAllText($dstDue, 'due-vecchio', [System.Text.Encoding]::UTF8)
        [System.IO.File]::SetLastWriteTimeUtc($dstDue, [datetime]::UtcNow.AddHours(-1))

        $nomi = [string[]]@('uno.txt', 'due.txt')
        $sync = New-SyncProva
        $job = New-Lavoro -Kind 'Files' -SourcePath $src -FileNames $nomi -DestPath $dst -OpMode 'COPY' -SpeedMode 'NORMAL'
        $job.Conflitti = 'SOSTITUISCI'
        $piano = [Trasf.Motore]::Analizza($src, $dst, $nomi, $null, $null, $sync.Prog)
        $res = Invoke-Trasferimento -Job $job -Piano $piano -Sync $sync -LogFile "$t12\robo.log" -ReportFile "$t12\resoconto.txt"

        Assert-Vero ($res.Esito -eq 'OK') "Esito atteso OK, ottenuto $($res.Esito) ($($res.Testo))"
        Assert-StessiByte (Join-Path $src 'uno.txt') (Join-Path $dst 'uno.txt')
        Assert-StessiByte (Join-Path $src 'due.txt') $dstDue
        Assert-Vero (-not (Test-Path -LiteralPath (Join-Path $dst 'escluso.txt'))) 'escluso.txt non doveva essere copiato'
    }
}
finally {
    try { [Trasf.Fragile]::Guasti = $null } catch {}
    Remove-Item -LiteralPath $radice -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host ''
Write-Host "Prove completate: $($script:Passate) superate, $($script:Fallite) fallite."
if ($script:Fallite -gt 0) { exit 1 }
exit 0
