# ==============================================================================
#  TRASFERISCI OVUNQUE v2 - prove automatiche (solo cartelle finte in %TEMP%)
#  Compila TrasferisciOvunque.exe con csc.exe (.NET 4.8) e testa tutto il motore.
#  Non tocca mai dischi reali ne' dati utente.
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

$radice = Join-Path ([System.IO.Path]::GetTempPath()) ("trasf_v2_prove_" + [guid]::NewGuid().ToString('N'))
[void][System.IO.Directory]::CreateDirectory($radice)
$exeTest = Join-Path $radice 'TrasferisciOvunque_test.exe'

try {
    # 1. Codifica UTF-8 con BOM + fine riga Windows (CRLF) sugli script PowerShell
    Invoke-Prova '1. Codifica UTF-8 con BOM e CRLF su compila.ps1 e prove.ps1' {
        foreach ($nome in 'compila.ps1', 'prove.ps1') {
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
        foreach ($nome in 'compila.ps1', 'prove.ps1') {
            $p = Join-Path $script:Cartella $nome
            $tok = $null; $err = $null
            [void][System.Management.Automation.Language.Parser]::ParseFile($p, [ref]$tok, [ref]$err)
            Assert-Vero ($err.Count -eq 0) "$nome ha $($err.Count) errori di sintassi: $($err[0].Message)"
        }
    }

    # 3. Compilazione pulita di TrasferisciOvunque.exe con compila.ps1
    Invoke-Prova '3. Compilazione pulita di TrasferisciOvunque.exe (.NET 4.8)' {
        $out = & (Join-Path $script:Cartella 'compila.ps1') -Uscita $exeTest 2>&1
        Assert-Vero ($LASTEXITCODE -eq 0) "compila.ps1 fallito: $out"
        Assert-Vero (Test-Path -LiteralPath $exeTest -PathType Leaf) 'Eseguibile di test non creato'
        $len = (Get-Item -LiteralPath $exeTest).Length
        Assert-Vero ($len -gt 30000) "Eseguibile troppo piccolo ($len byte)"
    }

    # Carica l'assembly compilato per le prove del motore
    [void][System.Reflection.Assembly]::LoadFrom($exeTest)
    [TrasferisciOvunque.NativeStorage]::ProgramDir = $script:Cartella

    # 4. Caricamento risorsa XAML MainWindow, sidebar 5 viste e controller in STA
    Invoke-Prova '4. Caricamento UI WPF MainWindow.xaml (sidebar 5 viste + controller)' {
        $resSta = & powershell.exe -NoProfile -STA -Command "[void][System.Reflection.Assembly]::LoadFrom('$exeTest'); `$w = [TrasferisciOvunque.Program]::LoadMainWindow(); `$c = New-Object TrasferisciOvunque.MainWindowController(`$w, [string[]]@(), `$true); `$c.PopulateDemoForScreenshots(); foreach (`$tab in 'NEW','TRANSFERS','DISKS','VERIFY','SETTINGS') { `$c.SelectMainTabForScreenshot(`$tab) }; if (`$w.FindName('SpeedCanvas') -and `$w.FindName('NavDisks') -and `$w.FindName('DropVisualBox') -and `$w.FindName('ChkConfirmClose')) { 'UI_OK' }"
        Assert-Vero ($resSta -contains 'UI_OK') "Verifica XAML fallita: $resSta"
    }

    # 5. Vettori ufficiali XXH64 e SHA-256 (streaming multi-blocco)
    Invoke-Prova '5. Vettori ufficiali XXH64 e SHA-256 (coerenza streaming)' {
        $emptyXxh = [TrasferisciOvunque.HashFactory]::ComputeBytesHex([byte[]]@(), [TrasferisciOvunque.HashKind]::Xxh64)
        Assert-Vero ($emptyXxh -eq 'ef46db3751d8e999') "XXH64 vuoto errato: $emptyXxh"

        $emptySha = [TrasferisciOvunque.HashFactory]::ComputeBytesHex([byte[]]@(), [TrasferisciOvunque.HashKind]::Sha256)
        Assert-Vero ($emptySha -eq 'e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855') "SHA-256 vuoto errato: $emptySha"

        $abcBytes = [System.Text.Encoding]::ASCII.GetBytes('abc')
        $abcSha = [TrasferisciOvunque.HashFactory]::ComputeBytesHex($abcBytes, [TrasferisciOvunque.HashKind]::Sha256)
        Assert-Vero ($abcSha -eq 'ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad') "SHA-256 'abc' errato: $abcSha"

        # Verifica streaming XXH64: calcolo in 1 colpo == calcolo a pezzetti irregolari
        $big = New-Object byte[] 131077
        (New-Object System.Random 77).NextBytes($big)
        $oneShot = [TrasferisciOvunque.HashFactory]::ComputeBytesHex($big, [TrasferisciOvunque.HashKind]::Xxh64)
        $h = New-Object TrasferisciOvunque.Xxh64Hasher
        $pos = 0
        foreach ($step in 1, 7, 19, 32, 63, 4096, 17, 50000) {
            if ($pos -ge $big.Length) { break }
            $take = [math]::Min($step, $big.Length - $pos)
            $h.Update($big, $pos, $take)
            $pos += $take
        }
        if ($pos -lt $big.Length) { $h.Update($big, $pos, $big.Length - $pos) }
        $streamed = $h.FinalizeHex()
        Assert-Vero ($oneShot -eq $streamed) "XXH64 streaming diverso da one-shot: $oneShot vs $streamed"
    }

    # 6. Controlli di sicurezza ValidatePair
    Invoke-Prova '6. Controlli sicurezza ValidatePair (stessa cartella, subcartella, MOVE radice/app)' {
        $src = Join-Path $radice 't6_src'
        $sub = Join-Path $src 'sotto'
        $dst = Join-Path $radice 't6_dst'
        [void][System.IO.Directory]::CreateDirectory($sub)
        [void][System.IO.Directory]::CreateDirectory($dst)

        Assert-Vero ([TrasferisciOvunque.NativeStorage]::ValidatePair($src, $src, 'COPY', $false) -ne '') 'Stessa cartella doveva essere rifiutata'
        Assert-Vero ([TrasferisciOvunque.NativeStorage]::ValidatePair($src, $sub, 'COPY', $false) -ne '') 'Destinazione dentro origine doveva essere rifiutata'
        Assert-Vero ([TrasferisciOvunque.NativeStorage]::ValidatePair('C:\', $dst, 'MOVE', $false) -ne '') 'MOVE su C:\ doveva essere rifiutato'
        Assert-Vero ([TrasferisciOvunque.NativeStorage]::ValidatePair($script:Cartella, $dst, 'MOVE', $false) -ne '') 'MOVE sulla cartella app doveva essere rifiutato'
    }

    # 7. COPIA con hash XXH64 al volo + verifica su disco + protezione conflitti LASCIA
    Invoke-Prova '7. COPIA XXH64 verificata e protezione file diversi (LASCIA)' {
        $src = Join-Path $radice 't7\src'
        $dst = Join-Path $radice 't7\dst'
        [void][System.IO.Directory]::CreateDirectory((Join-Path $src 'sub'))
        [void][System.IO.Directory]::CreateDirectory($dst)
        [System.IO.File]::WriteAllText((Join-Path $src 'nuovo.txt'), 'contenuto-nuovo-v2', [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText((Join-Path $src 'sub\altro.txt'), 'contenuto-sub-v2', [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText((Join-Path $src 'conflitto.txt'), 'nuovo-origine', [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText((Join-Path $dst 'conflitto.txt'), 'vecchio-destinazione', [System.Text.Encoding]::UTF8)

        $job = New-Object TrasferisciOvunque.TransferJob
        $job.Kind = 'Folder'; $job.SourcePath = $src; $job.DestPath = $dst
        $job.OpMode = 'COPY'; $job.SpeedMode = 'NORMAL'; $job.VerifyHash = $true
        $job.HashMode = [TrasferisciOvunque.HashKind]::Xxh64; $job.Conflitti = 'LASCIA'

        $plan = [TrasferisciOvunque.NativeStorage]::AnalyzePlan($src, $dst, $null, $null, $null, $null)
        $eng = New-Object TrasferisciOvunque.TransferEngine
        $res = $eng.ExecuteJob($job, $plan, "$radice\t7\resoconto.txt", "$radice\t7\danni.txt", $null)

        Assert-Vero ($res.Esito -eq 'AVVISI') "Esito atteso AVVISI, ottenuto $($res.Esito) ($($res.Testo))"
        Assert-Vero ($res.VerifiedCount -eq 2) "Attesi 2 file verificati, ottenuti $($res.VerifiedCount)"
        Assert-StessiByte (Join-Path $src 'nuovo.txt') (Join-Path $dst 'nuovo.txt')
        Assert-StessiByte (Join-Path $src 'sub\altro.txt') (Join-Path $dst 'sub\altro.txt')
        $cTxt = [System.IO.File]::ReadAllText((Join-Path $dst 'conflitto.txt'), [System.Text.Encoding]::UTF8)
        Assert-Vero ($cTxt -eq 'vecchio-destinazione') "File diverso sovrascritto: $cTxt"
        $parts = @(Get-ChildItem -LiteralPath $dst -Recurse -Filter '*.trasf.*' -Force -ErrorAction SilentlyContinue)
        Assert-Vero ($parts.Count -eq 0) "Rimasti file temporanei .trasf.*: $($parts.Count)"
    }

    # 8. Esclusioni esatte (*.htm non esclude .html)
    Invoke-Prova '8. Esclusioni esatte (*.htm non esclude .html)' {
        $src = Join-Path $radice 't8\src'
        $dst = Join-Path $radice 't8\dst'
        [void][System.IO.Directory]::CreateDirectory((Join-Path $src 'node_modules'))
        [System.IO.File]::WriteAllText((Join-Path $src 'pagina.html'), '<html>ok</html>', [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText((Join-Path $src 'vecchio.htm'), '<html>no</html>', [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText((Join-Path $src 'temp.tmp'), 'tmp', [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText((Join-Path $src 'node_modules\lib.js'), 'js', [System.Text.Encoding]::UTF8)

        [string[]]$pats = $null; [string]$err = ''
        $ok = [TrasferisciOvunque.NativeStorage]::ParseExclusions('*.htm; *.tmp; node_modules', [ref]$pats, [ref]$err)
        Assert-Vero $ok "ParseExclusions fallito: $err"

        $job = New-Object TrasferisciOvunque.TransferJob
        $job.SourcePath = $src; $job.DestPath = $dst; $job.OpMode = 'COPY'; $job.VerifyHash = $true
        foreach ($x in $pats) { $job.Escludi.Add($x) }

        $plan = [TrasferisciOvunque.NativeStorage]::AnalyzePlan($src, $dst, $null, $null, $pats, $null)
        $res = (New-Object TrasferisciOvunque.TransferEngine).ExecuteJob($job, $plan, "$radice\t8\resoconto.txt", "$radice\t8\danni.txt", $null)

        Assert-Vero ($res.Esito -eq 'OK') "Esito atteso OK, ottenuto $($res.Esito)"
        Assert-StessiByte (Join-Path $src 'pagina.html') (Join-Path $dst 'pagina.html')
        Assert-Vero (-not (Test-Path -LiteralPath (Join-Path $dst 'vecchio.htm'))) 'vecchio.htm doveva essere escluso'
        Assert-Vero (-not (Test-Path -LiteralPath (Join-Path $dst 'temp.tmp'))) 'temp.tmp doveva essere escluso'
        Assert-Vero (-not (Test-Path -LiteralPath (Join-Path $dst 'node_modules'))) 'node_modules doveva essere esclusa'
    }

    # 9. SPOSTA sicuro riuscito con SHA-256
    Invoke-Prova '9. SPOSTA sicuro riuscito (verifica SHA-256 + rimozione originali)' {
        $src = Join-Path $radice 't9\src'
        $dst = Join-Path $radice 't9\dst'
        [void][System.IO.Directory]::CreateDirectory((Join-Path $src 'sub'))
        $b1 = New-Object byte[] 16384; $b2 = New-Object byte[] 32768
        (New-Object System.Random 11).NextBytes($b1)
        (New-Object System.Random 22).NextBytes($b2)
        [System.IO.File]::WriteAllBytes((Join-Path $src 'uno.bin'), $b1)
        [System.IO.File]::WriteAllBytes((Join-Path $src 'sub\due.bin'), $b2)
        $rif1 = "$radice\t9\rif1.bin"; $rif2 = "$radice\t9\rif2.bin"
        [System.IO.File]::WriteAllBytes($rif1, $b1); [System.IO.File]::WriteAllBytes($rif2, $b2)

        $job = New-Object TrasferisciOvunque.TransferJob
        $job.SourcePath = $src; $job.DestPath = $dst; $job.OpMode = 'MOVE'
        $job.SpeedMode = 'FAST'; $job.VerifyHash = $true; $job.HashMode = [TrasferisciOvunque.HashKind]::Sha256

        $plan = [TrasferisciOvunque.NativeStorage]::AnalyzePlan($src, $dst, $null, $null, $null, $null)
        $res = (New-Object TrasferisciOvunque.TransferEngine).ExecuteJob($job, $plan, "$radice\t9\resoconto.txt", "$radice\t9\danni.txt", $null)

        Assert-Vero ($res.Esito -eq 'OK') "Esito atteso OK, ottenuto $($res.Esito) ($($res.Testo))"
        Assert-StessiByte $rif1 (Join-Path $dst 'uno.bin')
        Assert-StessiByte $rif2 (Join-Path $dst 'sub\due.bin')
        Assert-Vero (-not (Test-Path -LiteralPath $src)) 'Cartella origine doveva essere rimossa dopo SPOSTA'
    }

    # 10. Corruzione su disco intercettata: file NON promosso e SPOSTA non toglie alcun originale
    Invoke-Prova '10. Verifica hash intercetta 1 byte corrotto: scarta .part e blocca SPOSTA' {
        $src = Join-Path $radice 't10\src'
        $dst = Join-Path $radice 't10\dst'
        [void][System.IO.Directory]::CreateDirectory($src)
        [void][System.IO.Directory]::CreateDirectory($dst)
        $bOk = New-Object byte[] 8192; $bBad = New-Object byte[] 8192
        (New-Object System.Random 31).NextBytes($bOk)
        (New-Object System.Random 32).NextBytes($bBad)
        [System.IO.File]::WriteAllBytes((Join-Path $src 'sano.bin'), $bOk)
        [System.IO.File]::WriteAllBytes((Join-Path $src 'corrotto.bin'), $bBad)

        $corruptAction = [Action[string, string]]{
            param($rel, $partPath)
            if ($rel -eq 'corrotto.bin') {
                $bytes = [System.IO.File]::ReadAllBytes($partPath)
                $bytes[100] = $bytes[100] -bxor 0xFF
                [System.IO.File]::WriteAllBytes($partPath, $bytes)
            }
        }
        [TrasferisciOvunque.TransferEngine]::TestCorruptPartBeforeVerify = $corruptAction
        try {
            $job = New-Object TrasferisciOvunque.TransferJob
            $job.SourcePath = $src; $job.DestPath = $dst; $job.OpMode = 'MOVE'; $job.VerifyHash = $true
            $plan = [TrasferisciOvunque.NativeStorage]::AnalyzePlan($src, $dst, $null, $null, $null, $null)
            $res = (New-Object TrasferisciOvunque.TransferEngine).ExecuteJob($job, $plan, "$radice\t10\resoconto.txt", "$radice\t10\danni.txt", $null)
        }
        finally {
            [TrasferisciOvunque.TransferEngine]::TestCorruptPartBeforeVerify = $null
        }

        Assert-Vero ($res.Esito -eq 'ERRORE') "Atteso ERRORE su corruzione, ottenuto $($res.Esito)"
        Assert-Vero (-not (Test-Path -LiteralPath (Join-Path $dst 'corrotto.bin'))) 'Il file corrotto NON doveva ricevere il nome definitivo!'
        Assert-Vero (Test-Path -LiteralPath (Join-Path $src 'sano.bin')) 'sano.bin doveva restare in origine!'
        Assert-Vero (Test-Path -LiteralPath (Join-Path $src 'corrotto.bin')) 'corrotto.bin doveva restare in origine!'
    }

    # 11. Ripresa a meta' di un file grande (.trasf.part valido)
    Invoke-Prova '11. Ripresa a meta di un file grande da .trasf.part valido' {
        $src = Join-Path $radice 't11\src'
        $dst = Join-Path $radice 't11\dst'
        [void][System.IO.Directory]::CreateDirectory($src)
        [void][System.IO.Directory]::CreateDirectory($dst)

        $big = New-Object byte[] 2097152 # 2 MB
        (New-Object System.Random 55).NextBytes($big)
        $srcFile = Join-Path $src 'video_grande.bin'
        [System.IO.File]::WriteAllBytes($srcFile, $big)
        $fi = Get-Item -LiteralPath $srcFile

        # Prepara .trasf.part con il primo 1 MB esatto + .trasf.resume
        $dstFinal = Join-Path $dst 'video_grande.bin'
        $partPath = [TrasferisciOvunque.NativeStorage]::GetPartFilePath($dstFinal)
        $metaPath = [TrasferisciOvunque.NativeStorage]::GetResumeMetaPath($dstFinal)
        $half = New-Object byte[] 1048576
        [Array]::Copy($big, 0, $half, 0, 1048576)
        [System.IO.File]::WriteAllBytes($partPath, $half)
        [System.IO.File]::WriteAllText($metaPath, "$($fi.Length)|$($fi.LastWriteTimeUtc.Ticks)|XXH64", [System.Text.Encoding]::UTF8)

        $plan = [TrasferisciOvunque.NativeStorage]::AnalyzePlan($src, $dst, $null, $null, $null, $null)
        Assert-Vero ($plan.Voci[0].Parziale -and $plan.Voci[0].DLen -eq 1048576) 'AnalyzePlan doveva rilevare il file parziale riprendibile'

        $job = New-Object TrasferisciOvunque.TransferJob
        $job.SourcePath = $src; $job.DestPath = $dst; $job.OpMode = 'COPY'; $job.VerifyHash = $true
        $res = (New-Object TrasferisciOvunque.TransferEngine).ExecuteJob($job, $plan, "$radice\t11\resoconto.txt", "$radice\t11\danni.txt", $null)

        Assert-Vero ($res.Esito -eq 'OK') "Esito atteso OK, ottenuto $($res.Esito) ($($res.Testo))"
        Assert-Vero ($res.BytesResumed -eq 1048576) "Attesi 1048576 byte ripresi, ottenuti $($res.BytesResumed)"
        Assert-StessiByte $srcFile $dstFinal
        Assert-Vero (-not (Test-Path -LiteralPath $partPath)) '.trasf.part doveva essere promosso'
        Assert-Vero (-not (Test-Path -LiteralPath $metaPath)) '.trasf.resume doveva essere rimosso'
    }

    # 12. Ripresa con .trasf.part corrotto (riparte pulito da 0)
    Invoke-Prova '12. Ripresa con .trasf.part alterato riparte da capo pulita' {
        $src = Join-Path $radice 't12\src'
        $dst = Join-Path $radice 't12\dst'
        [void][System.IO.Directory]::CreateDirectory($src)
        [void][System.IO.Directory]::CreateDirectory($dst)

        $big = New-Object byte[] 1048576
        (New-Object System.Random 66).NextBytes($big)
        $srcFile = Join-Path $src 'file.bin'
        [System.IO.File]::WriteAllBytes($srcFile, $big)
        $fi = Get-Item -LiteralPath $srcFile

        $dstFinal = Join-Path $dst 'file.bin'
        $partPath = [TrasferisciOvunque.NativeStorage]::GetPartFilePath($dstFinal)
        $metaPath = [TrasferisciOvunque.NativeStorage]::GetResumeMetaPath($dstFinal)
        $half = New-Object byte[] 524288
        [Array]::Copy($big, 0, $half, 0, 524288)
        $half[50] = $half[50] -bxor 0xAA # corrotto!
        [System.IO.File]::WriteAllBytes($partPath, $half)
        [System.IO.File]::WriteAllText($metaPath, "$($fi.Length)|$($fi.LastWriteTimeUtc.Ticks)|XXH64", [System.Text.Encoding]::UTF8)

        $job = New-Object TrasferisciOvunque.TransferJob
        $job.SourcePath = $src; $job.DestPath = $dst; $job.OpMode = 'COPY'; $job.VerifyHash = $true
        $plan = [TrasferisciOvunque.NativeStorage]::AnalyzePlan($src, $dst, $null, $null, $null, $null)
        $res = (New-Object TrasferisciOvunque.TransferEngine).ExecuteJob($job, $plan, "$radice\t12\resoconto.txt", "$radice\t12\danni.txt", $null)

        Assert-Vero ($res.Esito -eq 'OK') "Esito atteso OK, ottenuto $($res.Esito)"
        Assert-Vero ($res.BytesResumed -eq 0) "Con .part alterato doveva ripartire da 0 (BytesResumed=$($res.BytesResumed))"
        Assert-StessiByte $srcFile $dstFinal
    }

    # 13. Pausa e Riprendi reali durante il trasferimento
    Invoke-Prova '13. Pausa e Riprendi durante la copia (GENTLE)' {
        $src = Join-Path $radice 't13\src'
        $dst = Join-Path $radice 't13\dst'
        [void][System.IO.Directory]::CreateDirectory($src)
        $data = New-Object byte[] 1572864 # 1.5 MB (6 blocchi in GENTLE)
        (New-Object System.Random 71).NextBytes($data)
        [System.IO.File]::WriteAllBytes((Join-Path $src 'pausa.bin'), $data)

        $job = New-Object TrasferisciOvunque.TransferJob
        $job.SourcePath = $src; $job.DestPath = $dst; $job.OpMode = 'COPY'; $job.SpeedMode = 'GENTLE'; $job.VerifyHash = $true
        $plan = [TrasferisciOvunque.NativeStorage]::AnalyzePlan($src, $dst, $null, $null, $null, $null)
        $eng = New-Object TrasferisciOvunque.TransferEngine
        $task = $eng.ExecuteJobAsync($job, $plan, "$radice\t13\resoconto.txt", "$radice\t13\danni.txt", $null)
        Start-Sleep -Milliseconds 30
        $eng.Pause()
        Assert-Vero $eng.IsPaused 'Engine doveva risultare in pausa'
        Start-Sleep -Milliseconds 120
        $eng.Resume()
        Assert-Vero (-not $eng.IsPaused) 'Engine doveva riprendere'
        $res = $task.GetAwaiter().GetResult()

        Assert-Vero ($res.Esito -eq 'OK') "Esito atteso OK, ottenuto $($res.Esito)"
        Assert-StessiByte (Join-Path $src 'pausa.bin') (Join-Path $dst 'pausa.bin')
    }

    # 14. Copia multi-destinazione (1 lettura -> 2 destinazioni verificate)
    Invoke-Prova '14. Copia multi-destinazione (1 origine -> 2 destinazioni verificate)' {
        $src = Join-Path $radice 't14\src'
        $dst1 = Join-Path $radice 't14\dst1'
        $dst2 = Join-Path $radice 't14\dst2'
        [void][System.IO.Directory]::CreateDirectory((Join-Path $src 'foto'))
        $b = New-Object byte[] 131072
        (New-Object System.Random 81).NextBytes($b)
        [System.IO.File]::WriteAllBytes((Join-Path $src 'foto\img.jpg'), $b)
        [System.IO.File]::WriteAllText((Join-Path $src 'note.txt'), 'multi-dest ok', [System.Text.Encoding]::UTF8)

        $job = New-Object TrasferisciOvunque.TransferJob
        $job.SourcePath = $src; $job.DestPath = $dst1
        $job.ExtraDestPaths.Add($dst2)
        $job.OpMode = 'COPY'; $job.VerifyHash = $true; $job.SaveChecksums = $true

        $plan = [TrasferisciOvunque.NativeStorage]::AnalyzePlan($src, $dst1, [string[]]@($dst2), $null, $null, $null)
        $res = (New-Object TrasferisciOvunque.TransferEngine).ExecuteJob($job, $plan, "$radice\t14\resoconto.txt", "$radice\t14\danni.txt", $null)

        Assert-Vero ($res.Esito -eq 'OK') "Esito atteso OK, ottenuto $($res.Esito) ($($res.Testo))"
        Assert-StessiByte (Join-Path $src 'foto\img.jpg') (Join-Path $dst1 'foto\img.jpg')
        Assert-StessiByte (Join-Path $src 'foto\img.jpg') (Join-Path $dst2 'foto\img.jpg')
        Assert-StessiByte (Join-Path $src 'note.txt') (Join-Path $dst1 'note.txt')
        Assert-StessiByte (Join-Path $src 'note.txt') (Join-Path $dst2 'note.txt')
        Assert-Vero (-not [string]::IsNullOrEmpty($res.ChecksumManifestPath) -and (Test-Path -LiteralPath $res.ChecksumManifestPath)) 'Elenco checksum non creato'
    }

    # 15. Verifica elenco checksum (.xxh64): integro, 1 byte alterato e file mancante
    Invoke-Prova '15. Verifica elenco checksum rileva file integro, modificato e mancante' {
        $dir = Join-Path $radice 't15\archivio'
        [void][System.IO.Directory]::CreateDirectory($dir)
        [System.IO.File]::WriteAllText((Join-Path $dir 'a.txt'), 'alpha', [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText((Join-Path $dir 'b.txt'), 'beta-originale', [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText((Join-Path $dir 'c.txt'), 'gamma', [System.Text.Encoding]::UTF8)

        $mf = Join-Path $dir 'archivio.xxh64'
        $gen = [TrasferisciOvunque.ChecksumManifest]::GenerateForFolder($dir, [TrasferisciOvunque.HashKind]::Xxh64, $mf, $null, $null, $null)
        Assert-Vero ($gen.Count -eq 3) "Attesi 3 record generati, ottenuti $($gen.Count)"

        $okAll = [TrasferisciOvunque.ChecksumManifest]::VerifyManifest($mf, $dir, $null, $null, $null)
        Assert-Vero ((@($okAll | Where-Object { $_.Status -eq 'OK' })).Count -eq 3) 'Tutti e 3 dovevano essere OK'

        # Altera b.txt e cancella c.txt
        [System.IO.File]::WriteAllText((Join-Path $dir 'b.txt'), 'beta-ALTERATO!', [System.Text.Encoding]::UTF8)
        Remove-Item -LiteralPath (Join-Path $dir 'c.txt') -Force

        $after = [TrasferisciOvunque.ChecksumManifest]::VerifyManifest($mf, $dir, $null, $null, $null)
        Assert-Vero ((@($after | Where-Object { $_.Status -eq 'OK' })).Count -eq 1) 'Atteso 1 OK'
        Assert-Vero ((@($after | Where-Object { $_.Status -eq 'MODIFICATO' })).Count -eq 1) 'Atteso 1 MODIFICATO'
        Assert-Vero ((@($after | Where-Object { $_.Status -eq 'MANCANTE' })).Count -eq 1) 'Atteso 1 MANCANTE'
    }

    # 16. Modalita' Disco danneggiato (solo COPIA, salta illeggibili, ricorda su 2a passata)
    Invoke-Prova '16. Modalita Disco danneggiato (rifiuta MOVE, salta errore 23, elenco recupero)' {
        $t16 = Join-Path $radice 't16'
        $src = Join-Path $t16 'src'; $dst = Join-Path $t16 'dst'; $logs = Join-Path $t16 'logs'
        [void][System.IO.Directory]::CreateDirectory($src)
        [void][System.IO.Directory]::CreateDirectory($dst)
        [void][System.IO.Directory]::CreateDirectory($logs)
        $reg = Join-Path $t16 'danneggiati.txt'

        $bSano = New-Object byte[] 614400; $bRotto = New-Object byte[] 614400
        (New-Object System.Random 91).NextBytes($bSano)
        (New-Object System.Random 92).NextBytes($bRotto)
        [System.IO.File]::WriteAllBytes((Join-Path $src 'sano.bin'), $bSano)
        [System.IO.File]::WriteAllBytes((Join-Path $src 'rotto.bin'), $bRotto)

        # Rifiuta MOVE + DAMAGED
        $jMove = New-Object TrasferisciOvunque.TransferJob
        $jMove.SourcePath = $src; $jMove.DestPath = $dst; $jMove.OpMode = 'MOVE'; $jMove.SpeedMode = 'DAMAGED'
        $pMove = [TrasferisciOvunque.NativeStorage]::AnalyzePlan($src, $dst, $null, $null, $null, $null)
        $rMove = (New-Object TrasferisciOvunque.TransferEngine).ExecuteJob($jMove, $pMove, "$logs\resoconto_m.txt", $reg, $null)
        Assert-Vero ($rMove.Esito -eq 'ERRORE' -and $rMove.Stato -eq 'Errore: solo COPIA') 'MOVE + DAMAGED doveva essere bloccato'

        # COPIA + DAMAGED con errore 23 simulato
        $g = New-Object 'System.Collections.Generic.Dictionary[string,int]'
        $g['rotto.bin'] = 23
        [TrasferisciOvunque.FragileEngine]::Guasti = $g
        try {
            $jCopy = New-Object TrasferisciOvunque.TransferJob
            $jCopy.SourcePath = $src; $jCopy.DestPath = $dst; $jCopy.OpMode = 'COPY'; $jCopy.SpeedMode = 'DAMAGED'
            $pCopy = [TrasferisciOvunque.NativeStorage]::AnalyzePlan($src, $dst, $null, $null, $null, $null)
            $rCopy = (New-Object TrasferisciOvunque.TransferEngine).ExecuteJob($jCopy, $pCopy, "$logs\resoconto_test.txt", $reg, $null)
        }
        finally {
            [TrasferisciOvunque.FragileEngine]::Guasti = $null
        }

        Assert-Vero ($rCopy.Esito -eq 'AVVISI') "Atteso AVVISI, ottenuto $($rCopy.Esito)"
        Assert-StessiByte (Join-Path $src 'sano.bin') (Join-Path $dst 'sano.bin')
        Assert-Vero (-not (Test-Path -LiteralPath (Join-Path $dst 'rotto.bin'))) 'rotto.bin non doveva restare in dst'
        Assert-Vero (Test-Path -LiteralPath (Join-Path $logs 'file_da_recuperare_test.txt')) 'Manca file_da_recuperare_test.txt'
        $gia = [TrasferisciOvunque.FragileEngine]::CountAlreadyMarked($pCopy, $reg)
        Assert-Vero ($gia -eq 1) "Atteso 1 file gia' segnato in danneggiati.txt, trovati $gia"
    }

    # 17. Persistenza queue.json e config.json (retrocompatibile con v1 + forza COPY su DAMAGED)
    Invoke-Prova '17. Salvataggio/ripristino queue.json e config.json (retrocompatibilita v1)' {
        $qPath = Join-Path $radice 'queue_v2.json'
        $j1 = New-Object TrasferisciOvunque.TransferJob
        $j1.SourcePath = "$radice\q_s1"; $j1.DestPath = "$radice\q_d1"; $j1.ExtraDestPaths.Add("$radice\q_d1b")
        $j1.OpMode = 'COPY'; $j1.HashMode = [TrasferisciOvunque.HashKind]::Sha256
        $j2 = New-Object TrasferisciOvunque.TransferJob
        $j2.SourcePath = "$radice\q_s2"; $j2.DestPath = "$radice\q_d2"; $j2.OpMode = 'MOVE'; $j2.SpeedMode = 'DAMAGED'

        [TrasferisciOvunque.StatePersistence]::SaveQueue($qPath, [TrasferisciOvunque.TransferJob[]]@($j1, $j2))
        $loaded = [TrasferisciOvunque.StatePersistence]::LoadQueue($qPath)
        Assert-Vero ($loaded.Count -eq 2) "Attesi 2 lavori caricati, ottenuti $($loaded.Count)"
        Assert-Vero ($loaded[0].ExtraDestPaths.Count -eq 1) 'ExtraDestPaths non preservata'
        Assert-Vero ($loaded[0].HashMode -eq [TrasferisciOvunque.HashKind]::Sha256) 'HashMode SHA-256 non preservato'
        Assert-Vero ($loaded[1].SpeedMode -eq 'DAMAGED' -and $loaded[1].OpMode -eq 'COPY') 'DAMAGED doveva essere forzato a COPY'

        # Config roundtrip
        $cPath = Join-Path $radice 'config_v2.json'
        $cfg = [TrasferisciOvunque.AppConfig]::CreateDefault()
        $cfg.DefaultHashMode = 'SHA-256'; $cfg.SaveChecksums = $true
        [TrasferisciOvunque.StatePersistence]::SaveConfig($cPath, $cfg)
        $cfg2 = [TrasferisciOvunque.StatePersistence]::LoadConfig($cPath)
        Assert-Vero ($cfg2.DefaultHashMode -eq 'SHA-256' -and $cfg2.SaveChecksums) 'Config v2 non ricaricata correttamente'
    }

    # 18. Copia file singoli (Kind=Files) con SOSTITUISCI + rilevamento scontri multi-destinazione
    Invoke-Prova '18. File singoli (SOSTITUISCI) e rilevamento scontri coda (FindQueueCollisions)' {
        $t18 = Join-Path $radice 't18'
        $src = Join-Path $t18 'src'; $dst = Join-Path $t18 'dst'
        [void][System.IO.Directory]::CreateDirectory($src)
        [void][System.IO.Directory]::CreateDirectory($dst)
        [System.IO.File]::WriteAllText((Join-Path $src 'uno.txt'), 'uno-ok', [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText((Join-Path $src 'due.txt'), 'due-nuovo', [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText((Join-Path $src 'escluso.txt'), 'non-copiare', [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText((Join-Path $dst 'due.txt'), 'due-vecchio', [System.Text.Encoding]::UTF8)

        $job = New-Object TrasferisciOvunque.TransferJob
        $job.Kind = 'Files'; $job.SourcePath = $src; $job.DestPath = $dst; $job.Conflitti = 'SOSTITUISCI'
        $job.FileNames.Add('uno.txt'); $job.FileNames.Add('due.txt')
        $plan = [TrasferisciOvunque.NativeStorage]::AnalyzePlan($src, $dst, $null, [string[]]@('uno.txt', 'due.txt'), $null, $null)
        $res = (New-Object TrasferisciOvunque.TransferEngine).ExecuteJob($job, $plan, "$t18\resoconto.txt", "$t18\danni.txt", $null)

        Assert-Vero ($res.Esito -eq 'OK') "Esito atteso OK, ottenuto $($res.Esito)"
        Assert-StessiByte (Join-Path $src 'uno.txt') (Join-Path $dst 'uno.txt')
        Assert-StessiByte (Join-Path $src 'due.txt') (Join-Path $dst 'due.txt')
        Assert-Vero (-not (Test-Path -LiteralPath (Join-Path $dst 'escluso.txt'))) 'escluso.txt non doveva essere copiato'

        # Scontri coda: 2 piani con stessa destinazione
        $p1 = [TrasferisciOvunque.NativeStorage]::AnalyzePlan($src, $dst, $null, [string[]]@('uno.txt'), $null, $null)
        $p2 = [TrasferisciOvunque.NativeStorage]::AnalyzePlan($src, $dst, $null, [string[]]@('uno.txt'), $null, $null)
        $coll = [TrasferisciOvunque.NativeStorage]::FindQueueCollisions([TrasferisciOvunque.TransferPlan[]]@($p1, $p2))
        Assert-Vero ($coll.Length -ge 1) 'FindQueueCollisions doveva segnalare lo scontro'
    }

    # 19. Conferma alla chiusura con la X (di default protegge da chiusure per sbaglio; disattivabile da config)
    Invoke-Prova '19. Conferma alla chiusura su X (blocca chiusura accidentale di default, chiude subito se disattivata)' {
        # 19a: default ConfirmOnClose = true -> premendo X resta aperto mostrando la conferma
        $t19a = Join-Path $radice 't19a_app'
        [void][System.IO.Directory]::CreateDirectory($t19a)
        $exe19a = Join-Path $t19a 'TrasferisciOvunque.exe'
        Copy-Item -LiteralPath $exeTest -Destination $exe19a -Force

        $pa = Start-Process -FilePath $exe19a -PassThru
        try {
            $okWin = $false
            for ($w = 0; $w -lt 40; $w++) {
                Start-Sleep -Milliseconds 100
                $pa.Refresh()
                if ($pa.HasExited) { throw "L'exe si e' chiuso prematuramente (ExitCode=$($pa.ExitCode))" }
                if ($pa.MainWindowHandle -ne [IntPtr]::Zero) { $okWin = $true; break }
            }
            Assert-Vero $okWin 'Finestra principale non comparsa (19a)'
            Start-Sleep -Milliseconds 250
            Assert-Vero ($pa.CloseMainWindow()) 'CloseMainWindow ha restituito False (19a)'
            Start-Sleep -Milliseconds 500
            $pa.Refresh()
            Assert-Vero (-not $pa.HasExited) 'Con ConfirmOnClose=true la finestra NON doveva chiudersi senza conferma!'
        }
        finally {
            if (-not $pa.HasExited) { try { $pa.Kill() } catch {} }
        }

        # 19b: ConfirmOnClose = false -> premendo X si chiude pulito in <3s salvando config.json
        $t19b = Join-Path $radice 't19b_app'
        [void][System.IO.Directory]::CreateDirectory($t19b)
        $exe19b = Join-Path $t19b 'TrasferisciOvunque.exe'
        Copy-Item -LiteralPath $exeTest -Destination $exe19b -Force
        [System.IO.File]::WriteAllText((Join-Path $t19b 'config.json'), '{"ConfirmOnClose":false}', [System.Text.Encoding]::UTF8)

        $pb = Start-Process -FilePath $exe19b -PassThru
        try {
            $okWin = $false
            for ($w = 0; $w -lt 40; $w++) {
                Start-Sleep -Milliseconds 100
                $pb.Refresh()
                if ($pb.HasExited) { throw "L'exe si e' chiuso prematuramente (ExitCode=$($pb.ExitCode))" }
                if ($pb.MainWindowHandle -ne [IntPtr]::Zero) { $okWin = $true; break }
            }
            Assert-Vero $okWin 'Finestra principale non comparsa (19b)'
            Start-Sleep -Milliseconds 250
            Assert-Vero ($pb.CloseMainWindow()) 'CloseMainWindow ha restituito False (19b)'
            $closed = $pb.WaitForExit(3000)
            Assert-Vero $closed 'L''exe non si e'' chiuso entro 3 secondi con ConfirmOnClose=false'
            Assert-Vero ($pb.ExitCode -eq 0) "ExitCode atteso 0, ottenuto $($pb.ExitCode)"
            Assert-Vero (Test-Path -LiteralPath (Join-Path $t19b 'config.json') -PathType Leaf) 'config.json non salvato'
        }
        finally {
            if (-not $pb.HasExited) { try { $pb.Kill() } catch {} }
        }
    }

    # 20. Auto-collaudo completo DENTRO TrasferisciOvunque.exe standalone (percorsi >260 char, multi-dest con preesistente, manifest, MoveFileExW)
    Invoke-Prova '20. Self-test end-to-end dentro exe standalone (percorsi >260 char, multi-dest, manifest)' {
        $t20 = Join-Path $radice 't20_standalone'
        [void][System.IO.Directory]::CreateDirectory($t20)
        $p20 = Start-Process -FilePath $exeTest -ArgumentList '--self-test', "`"$t20`"" -Wait -PassThru
        $resFile = Join-Path $t20 'selftest_result.txt'
        $txt = if (Test-Path -LiteralPath $resFile) { [System.IO.File]::ReadAllText($resFile, [System.Text.Encoding]::UTF8) } else { 'nessun file risultato' }
        Assert-Vero ($p20.ExitCode -eq 0 -and $txt -eq 'SELFTEST_OK') "Self-test standalone fallito (ExitCode=$($p20.ExitCode)): $txt"
    }

    # 21. SPOSTA su 2 destinazioni: un file gia' presente nella 2a destinazione (stessa dimensione e data) va confrontato via hash prima di togliere gli originali
    Invoke-Prova '21. SPOSTA su 2 destinazioni: file gia presente nella 2a verificato via hash (se diverso nessun originale tolto)' {
        # 21a: nella 2a destinazione c'e' gia' un file con stessa dimensione e data ma 1 byte diverso -> niente originali tolti
        $src = Join-Path $radice 't21a\src'
        $dst1 = Join-Path $radice 't21a\dst1'
        $dst2 = Join-Path $radice 't21a\dst2'
        [void][System.IO.Directory]::CreateDirectory($src)
        [void][System.IO.Directory]::CreateDirectory($dst2)
        $buono = New-Object byte[] 20000; $altro = New-Object byte[] 9000
        (New-Object System.Random 211).NextBytes($buono)
        (New-Object System.Random 212).NextBytes($altro)
        $falso = [byte[]]$buono.Clone()
        $falso[777] = $falso[777] -bxor 0xFF
        [System.IO.File]::WriteAllBytes((Join-Path $src 'foto.bin'), $buono)
        [System.IO.File]::WriteAllBytes((Join-Path $src 'altro.bin'), $altro)
        [System.IO.File]::WriteAllBytes((Join-Path $dst2 'foto.bin'), $falso)
        [System.IO.File]::SetLastWriteTimeUtc((Join-Path $dst2 'foto.bin'), [System.IO.File]::GetLastWriteTimeUtc((Join-Path $src 'foto.bin')))
        $rifFalso = "$radice\t21a\rif_falso.bin"
        [System.IO.File]::WriteAllBytes($rifFalso, $falso)

        $job = New-Object TrasferisciOvunque.TransferJob
        $job.SourcePath = $src; $job.DestPath = $dst1
        $job.ExtraDestPaths.Add($dst2)
        $job.OpMode = 'MOVE'; $job.VerifyHash = $true

        $plan = [TrasferisciOvunque.NativeStorage]::AnalyzePlan($src, $dst1, [string[]]@($dst2), $null, $null, $null)
        $res = (New-Object TrasferisciOvunque.TransferEngine).ExecuteJob($job, $plan, "$radice\t21a\resoconto.txt", "$radice\t21a\danni.txt", $null)

        Assert-Vero ($res.Esito -eq 'ERRORE') "21a: atteso ERRORE, ottenuto $($res.Esito) ($($res.Testo))"
        Assert-Vero (Test-Path -LiteralPath (Join-Path $src 'foto.bin')) '21a: foto.bin doveva restare in origine!'
        Assert-Vero (Test-Path -LiteralPath (Join-Path $src 'altro.bin')) '21a: altro.bin doveva restare in origine!'
        Assert-StessiByte $rifFalso (Join-Path $dst2 'foto.bin')

        # 21b: stessa situazione ma il file gia' presente e' davvero identico -> SPOSTA riesce e toglie gli originali
        $src = Join-Path $radice 't21b\src'
        $dst1 = Join-Path $radice 't21b\dst1'
        $dst2 = Join-Path $radice 't21b\dst2'
        [void][System.IO.Directory]::CreateDirectory($src)
        [void][System.IO.Directory]::CreateDirectory($dst2)
        [System.IO.File]::WriteAllBytes((Join-Path $src 'foto.bin'), $buono)
        [System.IO.File]::WriteAllBytes((Join-Path $src 'altro.bin'), $altro)
        [System.IO.File]::WriteAllBytes((Join-Path $dst2 'foto.bin'), $buono)
        [System.IO.File]::SetLastWriteTimeUtc((Join-Path $dst2 'foto.bin'), [System.IO.File]::GetLastWriteTimeUtc((Join-Path $src 'foto.bin')))
        $rifBuono = "$radice\t21b\rif_buono.bin"; $rifAltro = "$radice\t21b\rif_altro.bin"
        [System.IO.File]::WriteAllBytes($rifBuono, $buono); [System.IO.File]::WriteAllBytes($rifAltro, $altro)

        $job = New-Object TrasferisciOvunque.TransferJob
        $job.SourcePath = $src; $job.DestPath = $dst1
        $job.ExtraDestPaths.Add($dst2)
        $job.OpMode = 'MOVE'; $job.VerifyHash = $true

        $plan = [TrasferisciOvunque.NativeStorage]::AnalyzePlan($src, $dst1, [string[]]@($dst2), $null, $null, $null)
        $res = (New-Object TrasferisciOvunque.TransferEngine).ExecuteJob($job, $plan, "$radice\t21b\resoconto.txt", "$radice\t21b\danni.txt", $null)

        Assert-Vero ($res.Esito -eq 'OK') "21b: atteso OK, ottenuto $($res.Esito) ($($res.Testo))"
        Assert-StessiByte $rifBuono (Join-Path $dst1 'foto.bin')
        Assert-StessiByte $rifBuono (Join-Path $dst2 'foto.bin')
        Assert-StessiByte $rifAltro (Join-Path $dst1 'altro.bin')
        Assert-StessiByte $rifAltro (Join-Path $dst2 'altro.bin')
        Assert-Vero (-not (Test-Path -LiteralPath $src)) '21b: la cartella origine doveva essere rimossa dopo SPOSTA'
    }

    # 22. Finestra vera (fuori schermo) dentro l'exe: Interrompi a meta' di un file grande, poi Avvia coda deve ripartire e finire
    Invoke-Prova '22. Dopo Interrompi, Avvia coda riparte e completa il lavoro (finestra vera dentro exe)' {
        $t22 = Join-Path $radice 't22_app'
        [void][System.IO.Directory]::CreateDirectory($t22)
        $exe22 = Join-Path $t22 'TrasferisciOvunque.exe'
        Copy-Item -LiteralPath $exeTest -Destination $exe22 -Force
        $dati22 = Join-Path $t22 'dati'
        $p22 = Start-Process -FilePath $exe22 -ArgumentList '--self-test-ui', "`"$dati22`"" -PassThru
        if (-not $p22.WaitForExit(120000)) {
            try { $p22.Kill() } catch {}
            throw 'Auto-collaudo finestra non concluso entro 120 secondi'
        }
        $resFile = Join-Path $dati22 'selftest_ui_result.txt'
        $txt = if (Test-Path -LiteralPath $resFile) { [System.IO.File]::ReadAllText($resFile, [System.Text.Encoding]::UTF8) } else { 'nessun file risultato' }
        Assert-Vero ($p22.ExitCode -eq 0 -and $txt -eq 'SELFTEST_OK') "Auto-collaudo finestra fallito (ExitCode=$($p22.ExitCode)): $txt"
    }

    Invoke-Prova '23. Con 20.000 file la finestra non resta bloccata e il conteggio dei file e giusto (finestra vera dentro exe)' {
        $t23 = Join-Path $radice 't23_app'
        [void][System.IO.Directory]::CreateDirectory($t23)
        $exe23 = Join-Path $t23 'TrasferisciOvunque.exe'
        Copy-Item -LiteralPath $exeTest -Destination $exe23 -Force
        $dati23 = Join-Path $t23 'dati'
        $p23 = Start-Process -FilePath $exe23 -ArgumentList '--self-test-ui-many', "`"$dati23`"" -PassThru
        if (-not $p23.WaitForExit(300000)) {
            try { $p23.Kill() } catch {}
            throw 'Auto-collaudo con tanti file non concluso entro 300 secondi'
        }
        $resFile = Join-Path $dati23 'selftest_ui_molti_result.txt'
        $txt = if (Test-Path -LiteralPath $resFile) { [System.IO.File]::ReadAllText($resFile, [System.Text.Encoding]::UTF8) } else { 'nessun file risultato' }
        Assert-Vero ($p23.ExitCode -eq 0 -and $txt.StartsWith('SELFTEST_OK')) "Auto-collaudo con tanti file fallito (ExitCode=$($p23.ExitCode)): $txt"
        Write-Host "      $txt"
    }

    Invoke-Prova '24. Un errore imprevisto (nel motore o nella finestra) non chiude il programma e la coda poi riparte (finestra vera dentro exe)' {
        $t24 = Join-Path $radice 't24_app'
        [void][System.IO.Directory]::CreateDirectory($t24)
        $exe24 = Join-Path $t24 'TrasferisciOvunque.exe'
        Copy-Item -LiteralPath $exeTest -Destination $exe24 -Force
        $dati24 = Join-Path $t24 'dati'
        $p24 = Start-Process -FilePath $exe24 -ArgumentList '--self-test-ui-errore', "`"$dati24`"" -PassThru
        if (-not $p24.WaitForExit(120000)) {
            try { $p24.Kill() } catch {}
            throw 'Auto-collaudo errore imprevisto non concluso entro 120 secondi'
        }
        $resFile = Join-Path $dati24 'selftest_ui_errore_result.txt'
        $txt = if (Test-Path -LiteralPath $resFile) { [System.IO.File]::ReadAllText($resFile, [System.Text.Encoding]::UTF8) } else { 'nessun file risultato' }
        Assert-Vero ($p24.ExitCode -eq 0 -and $txt -eq 'SELFTEST_OK') "Auto-collaudo errore imprevisto fallito (ExitCode=$($p24.ExitCode)): $txt"
        $logErrori = @(Get-ChildItem -LiteralPath (Join-Path $t24 'logs') -Filter 'errore_*.txt' -ErrorAction SilentlyContinue)
        Assert-Vero ($logErrori.Count -ge 2) "Attesi almeno 2 file errore_*.txt in logs (motore e finestra), trovati $($logErrori.Count)"
    }
}
finally {
    try { [TrasferisciOvunque.FragileEngine]::Guasti = $null } catch {}
    try { [TrasferisciOvunque.TransferEngine]::TestCorruptPartBeforeVerify = $null } catch {}
    Remove-Item -LiteralPath $radice -Recurse -Force -ErrorAction SilentlyContinue
}

Write-Host ''
Write-Host "Prove v2 completate: $($script:Passate) superate, $($script:Fallite) fallite."
if ($script:Fallite -gt 0) { exit 1 }
exit 0
