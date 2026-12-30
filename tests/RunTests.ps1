$ErrorActionPreference = 'Stop'
[Reflection.Assembly]::LoadWithPartialName('System.Windows.Forms') | Out-Null
[Reflection.Assembly]::LoadWithPartialName('System.Drawing') | Out-Null

$exePath = Join-Path $PSScriptRoot '..\dist\GamepadTester.exe'
$asm = [Reflection.Assembly]::LoadFrom((Resolve-Path $exePath).Path)

$passed = 0
$failed = 0
function Assert-True($cond, $name) {
    if ($cond) {
        $script:passed++
        Write-Output ("[PASS] " + $name)
    } else {
        $script:failed++
        Write-Output ("[FAIL] " + $name)
    }
}

# Backup user %APPDATA%\GamepadTesterOffline files
$appDir = Join-Path ([Environment]::GetFolderPath('ApplicationData')) 'GamepadTesterOffline'
$filesToBackup = @('settings.json', 'history.tsv', 'app.log')
$backups = @{}
foreach ($f in $filesToBackup) {
    $fp = Join-Path $appDir $f
    if (Test-Path $fp) { $backups[$f] = [System.IO.File]::ReadAllBytes($fp) }
}

try {
    $snapType = $asm.GetType('GamepadTesterOffline.Models.ControllerSnapshot')
    $hidType = $asm.GetType('GamepadTesterOffline.Backends.SonyHidController')
    $themeType = $asm.GetType('GamepadTesterOffline.UI.Theme')
    $settingsType = $asm.GetType('GamepadTesterOffline.Backends.AppSettings')
    $loggerType = $asm.GetType('GamepadTesterOffline.Backends.AppLogger')
    $histType = $asm.GetType('GamepadTesterOffline.Backends.ShopHistoryLogger')
    $entryType = $asm.GetType('GamepadTesterOffline.Backends.ShopHistoryEntry')
    $mgrType = $asm.GetType('GamepadTesterOffline.Backends.GamepadManager')
    $ifaceType = $asm.GetType('GamepadTesterOffline.Backends.IGamepadBackend')
    $fallbackType = $asm.GetType('GamepadTesterOffline.Backends.FallbackGamepadPoller')

    # 1. Interface implementation check
    Assert-True ($ifaceType.IsAssignableFrom($hidType)) 'SonyHidController implements IGamepadBackend'
    Assert-True ($ifaceType.IsAssignableFrom($fallbackType)) 'FallbackGamepadPoller implements IGamepadBackend'

    # 2. Pure Binary Parser Test: DualShock 4 USB report 0x01
    $ds4Buf = New-Object byte[] 64
    $ds4Buf[0] = 0x01
    $ds4Buf[1] = 255   # LX = +1.0
    $ds4Buf[2] = 0     # LY = -1.0
    $ds4Buf[3] = 128; $ds4Buf[4] = 128
    $ds4Buf[5] = 0x20  # Cross pressed, D-Pad up = 0
    $ds4Buf[6] = 0x01  # L1 pressed
    $ds4Buf[7] = 0x01  # PS pressed
    $ds4Buf[8] = 200   # L2
    $ds4Buf[9] = 50    # R2
    $ds4Buf[30] = 0x1A # Cable + level 10 => 100% charging
    $sDs4 = [Activator]::CreateInstance($snapType)
    [GamepadTesterOffline.Backends.SonyHidController]::ParseDualShock4($ds4Buf, 64, $sDs4)
    Assert-True ($sDs4.LeftStickX -gt 0.98 -and $sDs4.LeftStickY -lt -0.98) 'DS4 USB sticks normalized correctly'
    Assert-True ($sDs4.Buttons.Cross -and $sDs4.Buttons.DPadUp -and $sDs4.Buttons.L1 -and $sDs4.Buttons.PS) 'DS4 USB button bits parsed'
    Assert-True ($sDs4.RawL2 -eq 200 -and $sDs4.IsCharging -and $sDs4.BatteryPercent -eq 100) 'DS4 USB trigger & battery parsed'

    # 3. Pure Binary Parser Test: DualSense Edge BT report 0x31 + paddles
    $ds5Buf = New-Object byte[] 78
    $ds5Buf[0] = 0x31
    $ds5Buf[2] = 128; $ds5Buf[3] = 128; $ds5Buf[4] = 0; $ds5Buf[5] = 255
    $ds5Buf[6] = 255  # L2 (baseOff=2, +4=6)
    $ds5Buf[7] = 128  # R2
    $ds5Buf[9] = 0x82 # DPad right (2) + Triangle (0x80)
    $ds5Buf[11] = 0xF4 # Mute(0x04) + FnL(0x10) + FnR(0x20) + PaddleL(0x40) + PaddleR(0x80)
    $ds5Buf[54] = 0x20 # Full battery (status=2)
    $sDs5 = [Activator]::CreateInstance($snapType)
    [GamepadTesterOffline.Backends.SonyHidController]::ParseDualSense($ds5Buf, 78, $sDs5)
    Assert-True ($sDs5.RightStickX -lt -0.98 -and $sDs5.RightStickY -gt 0.98) 'DualSense Edge BT sticks parsed'
    Assert-True ($sDs5.Buttons.Triangle -and $sDs5.Buttons.DPadRight -and $sDs5.Buttons.Mute) 'DualSense Edge buttons parsed'
    Assert-True ($sDs5.Buttons.FnLeft -and $sDs5.Buttons.FnRight -and $sDs5.Buttons.PaddleLeft -and $sDs5.Buttons.PaddleRight) 'DualSense Edge paddles (Fn1/Fn2/L4/R4) parsed'
    Assert-True ($sDs5.IsBatteryFull -and $sDs5.BatteryPercent -eq 100) 'DualSense BT battery full parsed'

    # 4. BT CRC32 deterministic verification
    $crc1 = [GamepadTesterOffline.Backends.SonyHidController]::ComputeBtCrc32([byte]0xA2, $ds5Buf, 74)
    $crc2 = [GamepadTesterOffline.Backends.SonyHidController]::ComputeBtCrc32([byte]0xA2, $ds5Buf, 74)
    Assert-True ($crc1 -eq $crc2 -and $crc1 -ne [uint32]0) 'ComputeBtCrc32 deterministic non-zero'

    # 5. Pure Binary Parser Test: Nintendo Switch Pro 0x30 (12-bit center calibration + buttons)
    $swBuf = New-Object byte[] 49
    $swBuf[0] = 0x30
    $swBuf[2] = 0x81 # Bat level 8 (100%) + charging
    $swBuf[3] = 0x88 # A (0x08) + ZR (0x80)
    $swBuf[4] = 0x21 # Minus (0x01) + Capture (0x20)
    $swBuf[5] = 0x42 # DPadUp (0x02) + L (0x40)
    # 12-bit center: 2048 -> LX=0x00,0x08 | LY=0x80 => data[6]=0x00, data[7]=0x08, data[8]=0x80
    $swBuf[6] = 0x00; $swBuf[7] = 0x08; $swBuf[8] = 0x80
    $swBuf[9] = 0x00; $swBuf[10] = 0x08; $swBuf[11] = 0x80
    $sSw = [Activator]::CreateInstance($snapType)
    [bool]$cInit = $false
    [int]$cLX = 2048; [int]$cLY = 2048; [int]$cRX = 2048; [int]$cRY = 2048
    [GamepadTesterOffline.Backends.SonyHidController]::ParseSwitchProPacket($swBuf, 49, $sSw, [ref]$cInit, [ref]$cLX, [ref]$cLY, [ref]$cRX, [ref]$cRY)
    Assert-True ($cInit -eq $true) 'SwitchPro calibration center initialized cleanly'
    Assert-True ($sSw.Buttons.Circle -and $sSw.Buttons.R2Digital -and $sSw.Buttons.Share -and $sSw.Buttons.TouchpadClick -and $sSw.Buttons.DPadUp -and $sSw.Buttons.L1) 'SwitchPro 0x30 buttons parsed'
    Assert-True ([math]::Abs($sSw.LeftStickX) -lt 0.02 -and $sSw.IsCharging -and $sSw.BatteryPercent -eq 100) 'SwitchPro 12-bit centered & battery parsed'

    # 6. Theme Resource Cache & DPI Scale check
    $themeType.GetMethod('InitializeDpi').Invoke($null, @())
    $themeType.GetMethod('InitializeFonts').Invoke($null, @())
    Assert-True ($themeType.GetField('DpiScale').GetValue($null) -ge 1.0) 'Theme DpiScale initialized >= 1.0'
    $f1 = $themeType.GetMethod('CachedUiFont').Invoke($null, @([float]9.0, [System.Drawing.FontStyle]::Bold))
    $f2 = $themeType.GetMethod('CachedUiFont').Invoke($null, @([float]9.0, [System.Drawing.FontStyle]::Bold))
    Assert-True ([object]::ReferenceEquals($f1, $f2)) 'Theme.CachedUiFont returns cached instance'
    $b1 = $themeType.GetMethod('CachedBrush').Invoke($null, @([System.Drawing.Color]::Cyan))
    $b2 = $themeType.GetMethod('CachedBrush').Invoke($null, @([System.Drawing.Color]::Cyan))
    Assert-True ([object]::ReferenceEquals($b1, $b2)) 'Theme.CachedBrush returns cached instance'

    # 7. AppSettings JSON Save & Load round-trip
    $cfg = [Activator]::CreateInstance($settingsType)
    $cfg.IsPersian = $true
    $cfg.ColorThemeIndex = 2
    $cfg.DeadzonePercent = 14
    $cfg.CircularityEnabled = $false
    $cfg.ActiveTab = 3
    $cfg.Save()
    $cfg2 = $settingsType.GetMethod('Load').Invoke($null, @())
    Assert-True ($cfg2.IsPersian -and $cfg2.ColorThemeIndex -eq 2 -and $cfg2.DeadzonePercent -eq 14 -and (-not $cfg2.CircularityEnabled) -and $cfg2.ActiveTab -eq 3) 'AppSettings JSON round-trip succeeded'

    # 8. AppLogger check
    $loggerType.GetMethod('Info').Invoke($null, @('Automated test runner verification'))
    $logPath = $loggerType.GetMethod('GetLogPath').Invoke($null, @())
    Assert-True ((Test-Path $logPath) -and ((Get-Content $logPath -Raw) -match 'Automated test runner verification')) 'AppLogger writes to app.log'

    # 9. ShopHistoryLogger 11-column TSV + CSV export check
    $histType.GetMethod('ClearAll').Invoke($null, @())
    $e = [Activator]::CreateInstance($entryType)
    $entryType.GetField('Timestamp').SetValue($e, '2026-12-09 11:30')
    $entryType.GetField('Model').SetValue($e, 'DualSense')
    $entryType.GetField('Mac').SetValue($e, 'AA:BB:CC:11:22:33')
    $entryType.GetField('LeftErr').SetValue($e, '5.2%')
    $entryType.GetField('RightErr').SetValue($e, '4.9%')
    $entryType.GetField('LeftDrift').SetValue($e, '0.014')
    $entryType.GetField('RightDrift').SetValue($e, '0.011')
    $entryType.GetField('Buttons').SetValue($e, '19/19')
    $entryType.GetField('Chatter').SetValue($e, '0')
    $entryType.GetField('Status').SetValue($e, 'FAIL')
    $entryType.GetField('Notes').SetValue($e, 'Drift replace L3')
    $histType.GetMethod('AppendEntry').Invoke($null, @($e))
    $rows = $histType.GetMethod('LoadRecent').Invoke($null, @(10, $null))
    $tmpCsv = Join-Path $PSScriptRoot 'gp_test_export.csv'
    $csvOk = [GamepadTesterOffline.Backends.ShopHistoryLogger]::ExportCsv([string]$tmpCsv, $null)
    $csvContent = [System.IO.File]::ReadAllText($tmpCsv, [System.Text.Encoding]::UTF8)
    [System.IO.File]::Delete($tmpCsv)
    Assert-True ($rows.Count -eq 1 -and $entryType.GetField('Status').GetValue($rows[0]) -eq 'FAIL' -and $csvOk -and $csvContent.Contains('Drift replace L3')) 'ShopHistoryLogger TSV + CSV export succeeded'

    # 10. GamepadManager & Controller Speaker routing/audio tests
    $mgr = [Activator]::CreateInstance($mgrType)
    $emptySnap = $mgr.Poll()
    Assert-True (-not $emptySnap.Connected) 'GamepadManager Poll safe when disconnected'
    $mgr.Dispose()

    $dsPkt = New-Object byte[] 48
    [GamepadTesterOffline.Backends.SonyHidController]::ApplySpeakerRoutingToDualSense($dsPkt, 1, $true)
    Assert-True ((($dsPkt[1] -band 0xB0) -eq 0xB0) -and $dsPkt[5] -eq 0x00 -and $dsPkt[6] -eq 0x62 -and $dsPkt[8] -eq 0x30) 'DualSense speaker HID routing flags set accurately'

    $ds4Pkt = New-Object byte[] 32
    [GamepadTesterOffline.Backends.SonyHidController]::ApplySpeakerRoutingToDualShock4($ds4Pkt, $false, $true)
    Assert-True ($ds4Pkt[1] -eq 0xB7 -and $ds4Pkt[19] -eq 0x00 -and $ds4Pkt[22] -eq 0x4E) 'DualShock 4 USB speaker HID flags set accurately'

    [int]$sr = 0
    $pcm = [GamepadTesterOffline.Backends.AudioTester]::BuildSpeakerChimePcm([ref]$sr)
    Assert-True ($sr -eq 48000 -and $pcm.Length -gt 190000) 'BuildSpeakerChimePcm generates 48kHz stereo PCM chime'
    [void][GamepadTesterOffline.Backends.AudioTester]::FindControllerOutputDeviceId()
    Assert-True $true 'AudioTester.FindControllerOutputDeviceId runs safely'

    # 11. Core Engines & ReportExporter unit tests
    $stk = New-Object GamepadTesterOffline.Core.StickMetricsEngine
    for ($i = 0; $i -lt 144; $i++) {
        $ang = ($i + 0.5) * 2.0 * [math]::PI / 144.0
        $sx = [float][math]::Cos($ang)
        $sy = [float][math]::Sin($ang)
        $stk.UpdateStick($sx, $sy, [byte]($i % 256), [byte](($i * 2) % 256), $false, $true)
    }
    [int]$cov = 0
    $cErr = $stk.ComputeAvgCircularityErrorPercent([ref]$cov)
    Assert-True ($cov -eq 100 -and $cErr -lt 1.0 -and $stk.UniqueSteps -eq 144) 'Core.StickMetricsEngine circularity & steps accurate'

    $pol = New-Object GamepadTesterOffline.Core.PollingMetricsEngine
    for ($k = 0; $k -lt 20; $k++) { $pol.PushInterval(4.0) }
    $pol.PushInterval(25.0) # > 2.4x median => packet drop
    Assert-True ($pol.DropCount -eq 1 -and $pol.SampleCount -eq 21 -and $pol.AvgHz -gt 150) 'Core.PollingMetricsEngine detects drop spike accurately'

    $cht = New-Object GamepadTesterOffline.Core.ButtonChatterEngine
    $freq = [System.Diagnostics.Stopwatch]::Frequency
    $bsOn = New-Object GamepadTesterOffline.Models.ButtonStates
    $bsOn.Cross = $true
    $bsOff = New-Object GamepadTesterOffline.Models.ButtonStates
    # Normal press -> release -> 35ms pause -> press (no chatter) -> release -> 6ms bounce -> press (1 chatter!)
    $cht.ProcessState($bsOn, 0, 0, [long]($freq * 0.100))
    $cht.ProcessState($bsOff, 0, 0, [long]($freq * 0.140))
    $cht.ProcessState($bsOn, 0, 0, [long]($freq * 0.175))
    $cht.ProcessState($bsOff, 0, 0, [long]($freq * 0.210))
    $cht.ProcessState($bsOn, 0, 0, [long]($freq * 0.216))
    Assert-True ($cht.Clicks[0] -eq 3 -and $cht.ChatterCount[0] -eq 1 -and $cht.GetTotalChatterCount() -eq 1) 'Core.ButtonChatterEngine distinguishes 6ms chatter vs 35ms click'

    $repData = New-Object GamepadTesterOffline.Backends.ReportExportData
    $repData.Snapshot = $sDs5
    $repData.AuthenticityVerdict = 'Genuine'
    $repData.ButtonsTested = 19; $repData.ButtonsTotal = 19
    $repData.HealthScore = 94
    $repData.LeftStickSectors = $stk.CopySectorRadii()
    $repData.RightStickSectors = $stk.CopySectorRadii()
    $htmlOut = [GamepadTesterOffline.Backends.ReportExporter]::BuildHtmlReport($repData)
    $txtOut = [GamepadTesterOffline.Backends.ReportExporter]::BuildTextReport($repData)
    Assert-True ($htmlOut.Contains('Controller Health') -and $htmlOut.Contains('<svg') -and $htmlOut.Contains('94/100') -and $txtOut.Contains('Genuine')) 'ReportExporter builds HTML+SVG & TXT reports cleanly'

    # Test PollingMetricsEngine latency histogram buckets
    $pollHist = New-Object GamepadTesterOffline.Core.PollingMetricsEngine
    for ($h = 0; $h -lt 8; $h++) { $pollHist.PushInterval(4.0) }
    for ($h = 0; $h -lt 2; $h++) { $pollHist.PushInterval(8.0) }
    $pctSum = $pollHist.PctUnder5ms + $pollHist.Pct5To10ms + $pollHist.Pct10To20ms + $pollHist.PctOver20ms
    Assert-True ($pollHist.PctUnder5ms -eq 80 -and $pollHist.Pct5To10ms -eq 20 -and $pctSum -eq 100) 'Core.PollingMetricsEngine computes 100% latency histogram accurately'

    # Test ControllerHealthScorer healthy & faulted grading
    $scoreClean = [GamepadTesterOffline.Core.ControllerHealthScorer]::ComputeHealthScore(3.2, 100, 3.8, 100, 0.015, 0.020, 0, 0)
    $scoreBad   = [GamepadTesterOffline.Core.ControllerHealthScorer]::ComputeHealthScore(18.0, 100, 14.0, 100, 0.16, 0.08, 4, 6)
    Assert-True ($scoreClean -eq 100 -and $scoreBad -lt 70 -and [GamepadTesterOffline.Core.ControllerHealthScorer]::GetGradeLabel($scoreClean) -eq 'A+') 'Core.ControllerHealthScorer scores healthy & drifted pads accurately'

    # Test AppSettings MAC-keyed deadzone profile save/load
    $cfgProfile = New-Object GamepadTesterOffline.Backends.AppSettings
    $cfgProfile.SetDeadzoneForMac('AA:BB:CC:11:22:33', 14)
    $cfgProfile.Save()
    $cfgProfile2 = [GamepadTesterOffline.Backends.AppSettings]::Load()
    [int]$loadedDz = 0
    $hitMac = $cfgProfile2.GetDeadzoneForMac('aa:bb:cc:11:22:33', [ref]$loadedDz)
    Assert-True ($hitMac -and $loadedDz -eq 14) 'AppSettings MAC-keyed deadzone profile saves & reloads cleanly'

    [GamepadTesterOffline.Core.SystemCaps]::Initialize()
    $hz = [GamepadTesterOffline.Core.SystemCaps]::MonitorHz
    $ivMin = [GamepadTesterOffline.Core.SystemCaps]::GetRecommendedUiIntervalMs($true, $true)
    $ivIdle = [GamepadTesterOffline.Core.SystemCaps]::GetRecommendedUiIntervalMs($false, $false)
    $ivRun = [GamepadTesterOffline.Core.SystemCaps]::GetRecommendedUiIntervalMs($false, $true)
    Assert-True ($hz -ge 30 -and $ivMin -eq 250 -and $ivIdle -eq 120 -and $ivRun -ge 8 -and $ivRun -le 20) 'Core.SystemCaps detects display & adaptive UI cadence'

    # Test StickMetricsEngine baseline capture + compare
    $stk.Reset()
    for ($k = 0; $k -lt 24; $k++) {
        $ang = $k * 2.0 * [math]::PI / 24.0
        $stk.UpdateStick([float](1.12 * [math]::Cos($ang)), [float](1.12 * [math]::Sin($ang)), 255, 128, $false, $true)
    }
    $capOk = $stk.CaptureBaseline()
    Assert-True ($capOk -and $stk.HasBaseline -and $stk.BaselineErrPercent -gt 8.0) 'Core.StickMetricsEngine captures circularity baseline cleanly'

    # Test MAC lookup & thermal receipt HTML + SVG
    $macHit = [GamepadTesterOffline.Backends.ShopHistoryLogger]::FindLatestByMac('AA:BB:CC:11:22:33')
    $receiptHtml = [GamepadTesterOffline.Backends.ReportExporter]::BuildThermalReceiptHtml($repData, $macHit)
    Assert-True ($macHit -ne $null -and $receiptHtml.Contains('GAMEPAD SERVICE RECEIPT') -and $receiptHtml.Contains('<svg') -and $receiptHtml.Contains('Previous Visit')) 'ShopHistoryLogger FindLatestByMac & BuildThermalReceiptHtml+SVG work'

    # Test safe cross-OS helpers (Interference + XboxTriggerRumble)
    $null = [GamepadTesterOffline.Backends.HidDeviceEnumerator]::DetectInterferingSoftware()
    $null = [GamepadTesterOffline.Backends.XboxTriggerRumble]::TrySetImpulseTriggers(99, 0.2, 0.2, 0.1, 0.1)
    Assert-True $true 'Interference detection & late-bound XboxTriggerRumble safe on current OS'

    # Test separated SonyProtocolParsers directly + FillTriggerBlock + LocalizationStrings + GamepadManager Disconnected reuse
    $pktTrig = New-Object byte[] 48
    [GamepadTesterOffline.Backends.SonyProtocolParsers]::FillTriggerBlock($pktTrig, 11, [GamepadTesterOffline.Models.AdaptiveTriggerMode]::Weapon, [byte]6)
    [GamepadTesterOffline.UI.Theme]::IsPersian = $true
    $locTitleFa = [GamepadTesterOffline.Core.LocalizationStrings]::Get('app.title')
    [GamepadTesterOffline.UI.Theme]::IsPersian = $false
    $locTitleEn = [GamepadTesterOffline.Core.LocalizationStrings]::Get('app.title')
    $gmPoll = New-Object GamepadTesterOffline.Backends.GamepadManager
    $pollRefA = $gmPoll.Poll(); $pollRefB = $gmPoll.Poll()
    $gmPoll.Dispose()
    Assert-True ($pktTrig[11] -eq 0x25 -and $locTitleFa.Contains('تست') -and $locTitleEn.Contains('Tester') -and [object]::ReferenceEquals($pollRefA, $pollRefB)) 'SonyProtocolParsers, LocalizationStrings & zero-alloc Poll() work'

    # Instantiate MainForm cleanly + test header stability, widened device combo, HardwareLab contracts & language switch reliability
    $mfFlags = [System.Reflection.BindingFlags]'Instance,NonPublic,Public'
    $mainFormTest = New-Object GamepadTesterOffline.MainForm
    $mainFormTest.Size = New-Object System.Drawing.Size(1340, 810)
    $formConstructed = ($mainFormTest -ne $null -and $mainFormTest.Controls.Count -gt 0)
    Assert-True $formConstructed 'MainForm constructs cleanly without runtime control exceptions'

    $layoutTop = $mainFormTest.GetType().GetMethod('LayoutTopBar', $mfFlags)
    $applyLoc  = $mainFormTest.GetType().GetMethod('ApplyLocalization', $mfFlags)
    $rateBadge = $mainFormTest.GetType().GetField('_lblRateBadge', $mfFlags).GetValue($mainFormTest)
    $btnRef    = $mainFormTest.GetType().GetField('_btnRefresh', $mfFlags).GetValue($mainFormTest)
    $btnLangT  = $mainFormTest.GetType().GetField('_btnLang', $mfFlags).GetValue($mainFormTest)
    $cmbDevT   = $mainFormTest.GetType().GetField('_cmbDevices', $mfFlags).GetValue($mainFormTest)
    $hwLabT    = $mainFormTest.GetType().GetField('_hardwareLab', $mfFlags).GetValue($mainFormTest)
    $layoutTop.Invoke($mainFormTest, @())
    $bRef0 = $btnRef.Bounds; $bLang0 = $btnLangT.Bounds; $bRate0 = $rateBadge.Bounds
    $rateBadge.Text = '999 Hz (1.0 ms)'; $layoutTop.Invoke($mainFormTest, @())
    $bRef1 = $btnRef.Bounds; $bLang1 = $btnLangT.Bounds; $bRate1 = $rateBadge.Bounds
    Assert-True ($bRef0 -eq $bRef1 -and $bLang0 -eq $bLang1 -and $bRate0.Width -eq $bRate1.Width) 'Header buttons & rate badge keep fixed geometry across polling rate changes'
    Assert-True ($cmbDevT.Width -ge 240 -and ($hwLabT -is [GamepadTesterOffline.UI.IThemeableView]) -and ($hwLabT -is [GamepadTesterOffline.UI.ILocalizableView])) 'Device selector widened (>=240px) & HardwareLab implements view contracts'

    # Test DarkComboBox auto-fits wide popup width to longest item text
    $cmbPopupTest = New-Object GamepadTesterOffline.UI.DarkComboBox
    $cmbPopupTest.Size = New-Object System.Drawing.Size(160, 26)
    $cmbPopupTest.Font = [GamepadTesterOffline.UI.Theme]::CachedLatinFont(9.0, [System.Drawing.FontStyle]::Regular)
    [void]$cmbPopupTest.Items.Add('Xbox / XInput Controller #1 (Very Long Label)')
    $cmbPopupTest.SelectedIndex = 0
    $cmbPopupTest.CreateControl()
    $cmbPopupTest.OpenCustomPopup()
    $popDD = $cmbPopupTest.GetType().GetField('_dropDown', $mfFlags).GetValue($cmbPopupTest)
    $popWidened = ($popDD -ne $null -and $popDD.Width -gt 240)
    $cmbPopupTest.CloseCustomPopup()
    $cmbPopupTest.Dispose()
    Assert-True $popWidened 'DarkComboBox popup widens automatically to fit long device labels'

    # Test DarkButton real Win32 mouse clicks AND rapid clicks (must fire Click ONCE per click, never twice!)
    $wasFa = [GamepadTesterOffline.UI.Theme]::IsPersian
    $mdMethod = $btnLangT.GetType().GetMethod('OnMouseDown', $mfFlags)
    $muMethod = $btnLangT.GetType().GetMethod('OnMouseUp', $mfFlags)
    $meArgs = (New-Object System.Windows.Forms.MouseEventArgs([System.Windows.Forms.MouseButtons]::Left, 1, 10, 10, 0)).PSObject.BaseObject
    [object[]]$meWrap = @($meArgs)
    $mdMethod.Invoke($btnLangT, $meWrap); $muMethod.Invoke($btnLangT, $meWrap)
    $afterFirst = [GamepadTesterOffline.UI.Theme]::IsPersian
    $mdMethod.Invoke($btnLangT, $meWrap); $muMethod.Invoke($btnLangT, $meWrap)
    $afterSecond = [GamepadTesterOffline.UI.Theme]::IsPersian

    # Also test real Win32 WM_LBUTTONDOWN / WM_LBUTTONUP message path on DarkButton
    $btnW32Src = @'
using System;
using System.Runtime.InteropServices;
public static class BtnW32 {
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
}
'@
    Add-Type -TypeDefinition $btnW32Src -ErrorAction SilentlyContinue
    $mainFormTest.CreateControl()
    $btnLangT.CreateControl()
    $lpClick = [IntPtr]((12 -shl 16) -bor 20)
    [void][BtnW32]::SendMessage($btnLangT.Handle, 0x0201, [IntPtr]1, $lpClick)
    [void][BtnW32]::SendMessage($btnLangT.Handle, 0x0202, [IntPtr]0, $lpClick)
    $afterWin32Click = [GamepadTesterOffline.UI.Theme]::IsPersian
    [GamepadTesterOffline.UI.Theme]::IsPersian = $false
    $applyLoc.Invoke($mainFormTest, @())
    $mainFormTest.Dispose()
    Assert-True ($afterFirst -ne $wasFa -and $afterSecond -eq $wasFa -and $afterWin32Click -ne $afterSecond) 'DarkButton language toggle fires once cleanly on both direct and Win32 mouse clicks'

    # Multi-theme ProLabControl + DarkComboBox white-artifact regression test
    $plFlags = [System.Reflection.BindingFlags]'Instance,NonPublic,Public'
    $maxArtifactLum = 0
    $proLabTest = New-Object GamepadTesterOffline.UI.ProLabControl
    $proLabTest.Size = New-Object System.Drawing.Size(520, 260)
    $proLabTest.CreateControl()
    foreach ($tIdx in @(0, 1, 2, 3)) {
        [GamepadTesterOffline.UI.Theme]::ApplyColorTheme($tIdx)
        $proLabTest.ApplyThemeRefresh()
        $bmpPl = New-Object System.Drawing.Bitmap(520, 260)
        $proLabTest.DrawToBitmap($bmpPl, (New-Object System.Drawing.Rectangle(0, 0, 520, 260)))
        foreach ($fName in @('_cbMic', '_cbSpk', '_btnTone', '_btnStatus')) {
            $ctrl = $proLabTest.GetType().GetField($fName, $plFlags).GetValue($proLabTest)
            if ($ctrl -ne $null -and $ctrl.Width -gt 4 -and $ctrl.Height -gt 4) {
                $b = $ctrl.Bounds
                foreach ($pt in @(
                    (New-Object System.Drawing.Point($b.X, $b.Y)),
                    (New-Object System.Drawing.Point(($b.Right - 1), $b.Y)),
                    (New-Object System.Drawing.Point($b.X, ($b.Bottom - 1))),
                    (New-Object System.Drawing.Point(($b.Right - 1), ($b.Bottom - 1))),
                    (New-Object System.Drawing.Point(($b.X + 4), $b.Y)),
                    (New-Object System.Drawing.Point($b.X, ($b.Y + 4)))
                )) {
                    $px = $bmpPl.GetPixel($pt.X, $pt.Y)
                    $lum = ($px.R + $px.G + $px.B) / 3.0
                    if ($lum -gt $maxArtifactLum) { $maxArtifactLum = $lum }
                }
            }
        }
        $bmpPl.Dispose()
    }
    [GamepadTesterOffline.UI.Theme]::ApplyColorTheme(0)
    $proLabTest.Dispose()
    Assert-True ($maxArtifactLum -lt 140) ("ProLabControl + DarkComboBox zero white corner artifacts across dark themes (maxLum=" + [int]$maxArtifactLum + ")")

    # GDI stress test: 250 painted frames without handle bloat
    Add-Type -AssemblyName System.Windows.Forms
    Add-Type -AssemblyName System.Drawing
    $stressCanvas = New-Object GamepadTesterOffline.UI.ControllerCanvas
    $stressCanvas.Size = New-Object System.Drawing.Size(520, 320)
    $bmpStress = New-Object System.Drawing.Bitmap(520, 320)
    $gStress = [System.Drawing.Graphics]::FromImage($bmpStress)
    $procCur = [System.Diagnostics.Process]::GetCurrentProcess()
    $stressCanvas.UpdateState($sDs5, [System.Drawing.Color]::Cyan, 120, 120)
    # Warm up caches first
    for ($w = 0; $w -lt 10; $w++) { $stressCanvas.DrawToBitmap($bmpStress, (New-Object System.Drawing.Rectangle(0,0,520,320))) }
    [GC]::Collect(); [GC]::WaitForPendingFinalizers()
    $hBefore = $procCur.HandleCount
    for ($iter = 0; $iter -lt 250; $iter++) {
        $stressCanvas.DrawToBitmap($bmpStress, (New-Object System.Drawing.Rectangle(0,0,520,320)))
    }
    [GC]::Collect(); [GC]::WaitForPendingFinalizers()
    $procCur.Refresh()
    $hDelta = $procCur.HandleCount - $hBefore
    $gStress.Dispose(); $bmpStress.Dispose(); $stressCanvas.Dispose()
    Assert-True ($hDelta -lt 40) ("ControllerCanvas 250-frame render zero handle bloat (delta=" + $hDelta + ")")

    # 3rd-party controller classification tests
    $kOut = [GamepadTesterOffline.Models.ControllerKind]::None
    $tpOut = $false
    $nmOut = ""
    [void][GamepadTesterOffline.Backends.HidDeviceEnumerator]::ClassifyHidDevice([uint16]0x054C, [uint16]0x0CE6, [uint16]64, "DualSense Wireless Controller", [ref]$kOut, [ref]$tpOut, [ref]$nmOut)
    $sonyOk = ($kOut -eq [GamepadTesterOffline.Models.ControllerKind]::DualSense -and -not $tpOut)
    [void][GamepadTesterOffline.Backends.HidDeviceEnumerator]::ClassifyHidDevice([uint16]0x057E, [uint16]0x2009, [uint16]64, "Pro Controller", [ref]$kOut, [ref]$tpOut, [ref]$nmOut)
    $swOk = ($kOut -eq [GamepadTesterOffline.Models.ControllerKind]::SwitchPro -and -not $tpOut)
    [void][GamepadTesterOffline.Backends.HidDeviceEnumerator]::ClassifyHidDevice([uint16]0x0F0D, [uint16]0x00EE, [uint16]64, "HORI Fighting Commander PS4", [ref]$kOut, [ref]$tpOut, [ref]$nmOut)
    $horiOk = ($kOut -eq [GamepadTesterOffline.Models.ControllerKind]::DualShock4 -and $tpOut)
    [void][GamepadTesterOffline.Backends.HidDeviceEnumerator]::ClassifyHidDevice([uint16]0x2DC8, [uint16]0x3010, [uint16]64, "8BitDo Pro Controller", [ref]$kOut, [ref]$tpOut, [ref]$nmOut)
    $bitdoOk = ($kOut -eq [GamepadTesterOffline.Models.ControllerKind]::SwitchPro -and $tpOut)
    [void][GamepadTesterOffline.Backends.HidDeviceEnumerator]::ClassifyHidDevice([uint16]0x1234, [uint16]0x5678, [uint16]12, "USB Generic Gamepad", [ref]$kOut, [ref]$tpOut, [ref]$nmOut)
    $genOk = ($kOut -eq [GamepadTesterOffline.Models.ControllerKind]::GenericHid -and $tpOut)
    Assert-True ($sonyOk -and $swOk -and $horiOk -and $bitdoOk -and $genOk) 'HidDeviceEnumerator.ClassifyHidDevice identifies official & 3rd-party HID controllers cleanly'

    # Split backends (FallbackGamepadPoller XInput/WinMM delegation + GenericHidController) instantiation & safe Poll/Dispose
    $dXi = New-Object GamepadTesterOffline.Models.DetectedDeviceInfo
    $dXi.Id = "XINPUT_3"; $dXi.Kind = [GamepadTesterOffline.Models.ControllerKind]::XInput; $dXi.SlotIndex = 3
    $dWm = New-Object GamepadTesterOffline.Models.DetectedDeviceInfo
    $dWm.Id = "WINMM_15"; $dWm.Kind = [GamepadTesterOffline.Models.ControllerKind]::GenericWinMM; $dWm.SlotIndex = 15
    $dGh = New-Object GamepadTesterOffline.Models.DetectedDeviceInfo
    $dGh.Id = "HID_TEST"; $dGh.Kind = [GamepadTesterOffline.Models.ControllerKind]::GenericHid; $dGh.DevicePath = ""; $dGh.VendorId = 0x1234; $dGh.ProductId = 0x5678
    $pXi = New-Object GamepadTesterOffline.Backends.FallbackGamepadPoller($dXi)
    $pWm = New-Object GamepadTesterOffline.Backends.FallbackGamepadPoller($dWm)
    $pGh = New-Object GamepadTesterOffline.Backends.GenericHidController($dGh)
    $beOk = ($pXi -is [GamepadTesterOffline.Backends.IGamepadBackend]) -and ($pWm -is [GamepadTesterOffline.Backends.IGamepadBackend]) -and ($pGh -is [GamepadTesterOffline.Backends.IGamepadBackend])
    $sXi = $pXi.GetSnapshot(); $sWm = $pWm.GetSnapshot(); $sGh = $pGh.GetSnapshot()
    $pXi.Dispose(); $pWm.Dispose(); $pGh.Dispose()
    Assert-True ($beOk -and ($sXi -ne $null) -and ($sWm -ne $null) -and ($sGh -ne $null) -and -not $sGh.Connected) 'FallbackGamepadPoller (XInput/WinMM) & GenericHidController implement IGamepadBackend safely'

    # DiagnosticsSession orchestration tests
    $sessSettings = New-Object GamepadTesterOffline.Backends.AppSettings
    $sessSettings.SetDeadzoneForMac("AA:BB:CC:DD:EE:FF", 14)
    $sess = New-Object GamepadTesterOffline.Core.DiagnosticsSession($sessSettings)
    $sigList = New-Object 'System.Collections.Generic.List[GamepadTesterOffline.Models.DetectedDeviceInfo]'
    $sigList.Add($dXi); $sigList.Add($dGh)
    $sig = [GamepadTesterOffline.Core.DiagnosticsSession]::BuildDeviceSignature($sigList)
    $snapMac = New-Object GamepadTesterOffline.Models.ControllerSnapshot
    $snapMac.Connected = $true
    if (-not $snapMac.HardwareInfo) { $snapMac.HardwareInfo = New-Object GamepadTesterOffline.Models.ControllerHardwareInfo }
    $snapMac.HardwareInfo.MacAddress = "AA:BB:CC:DD:EE:FF"
    $dzOut = 0
    $dzResolved = $sess.TryResolveNewMacDeadzone($snapMac, [ref]$dzOut)
    $repData = [GamepadTesterOffline.Core.DiagnosticsSession]::BuildReportData($snapMac, "OK", "Clean", 4.0, 95, 0.01, 0.002, $null, 5.0, 92, 0.02, 0.003, $null, 255, 255, 16, 16, 0, 0)
    $sess.Dispose()
    Assert-True ((-not [string]::IsNullOrEmpty($sig)) -and $dzResolved -and ($dzOut -eq 14) -and ($repData.HealthScore -gt 80)) 'DiagnosticsSession signature, MAC deadzone resolution & BuildReportData work'

    # LocalizationStrings completeness & Persian colon rule
    $locOk = $true
    $locBadKey = ""
    $allLocKeys = [GamepadTesterOffline.Core.LocalizationStrings]::GetAllKeys()
    $keyCount = 0
    foreach ($lk in $allLocKeys) {
        $keyCount++
        $enV = [GamepadTesterOffline.Core.LocalizationStrings]::Get($lk, $false)
        $faV = [GamepadTesterOffline.Core.LocalizationStrings]::Get($lk, $true)
        $faNoFmt = [regex]::Replace($faV, '\{[^}]*\}', '')
        if ([string]::IsNullOrWhiteSpace($enV) -or [string]::IsNullOrWhiteSpace($faV) -or $faNoFmt.Contains(':')) {
            $locOk = $false; $locBadKey = $lk; break
        }
    }
    Assert-True ($locOk -and $keyCount -ge 60) ("LocalizationStrings complete (" + $keyCount + " keys) with zero colons in Persian" + $(if ($locBadKey) { " [bad: $locBadKey]" } else { "" }))

    # HeaderBarControl view contracts & telemetry update + Theme.Shutdown re-init safety
    $hdrCtrl = New-Object GamepadTesterOffline.UI.HeaderBarControl
    $hdrCtrl.Size = New-Object System.Drawing.Size(1480, 56)
    $hdrOk = ($hdrCtrl -is [GamepadTesterOffline.UI.IThemeableView]) -and ($hdrCtrl -is [GamepadTesterOffline.UI.ILocalizableView])
    $hdrCtrl.ApplyLocalization(); $hdrCtrl.ApplyTheme(); $hdrCtrl.UpdateTelemetry($snapMac); $hdrCtrl.LayoutHeader()
    $hdrCtrl.Dispose()
    [GamepadTesterOffline.UI.Theme]::Shutdown()
    [GamepadTesterOffline.UI.Theme]::InitializeFonts()
    $reFont = [GamepadTesterOffline.UI.Theme]::CachedUiFont(9.0)
    Assert-True ($hdrOk -and $reFont -ne $null) 'HeaderBarControl implements view contracts & Theme.Shutdown re-initializes cleanly'

    # SDK / Win8 x86 Binary & Dependency verification
    $mainAsm = [GamepadTesterOffline.MainForm].Assembly
    $peKind = [System.Reflection.PortableExecutableKinds]::NotAPortableExecutableImage
    $peMach = [System.Reflection.ImageFileMachine]::I386
    $mainAsm.GetModules()[0].GetPEKind([ref]$peKind, [ref]$peMach)
    $refNames = @($mainAsm.GetReferencedAssemblies() | ForEach-Object { $_.Name })
    $allowedRefs = @('mscorlib', 'System', 'System.Drawing', 'System.Windows.Forms', 'Microsoft.Web.WebView2.Core', 'Microsoft.Web.WebView2.WinForms')
    $unexpectedRefs = @($refNames | Where-Object { $allowedRefs -notcontains $_ })
    $isTrueX86 = (($peKind -band [System.Reflection.PortableExecutableKinds]::Required32Bit) -ne 0) -and ($peMach -eq [System.Reflection.ImageFileMachine]::I386)
    Assert-True ($isTrueX86 -and $mainAsm.ImageRuntimeVersion -eq 'v4.0.30319' -and $unexpectedRefs.Count -eq 0 -and $refNames.Count -le 6) ('Minimal 6-assembly footprint (Core BCL + WebView2), true x86 PE & CLR v4.0.30319 (' + ($refNames -join ',') + ')')

    # P/Invoke System32 hardening & app.manifest Win8+DPI checks
    $rootDir = Split-Path -Parent $PSScriptRoot
    $nmClass = $mainAsm.GetType('GamepadTesterOffline.Backends.NativeMethods')
    $pinvokes = @($nmClass.GetMethods([System.Reflection.BindingFlags]'Static,NonPublic,Public') | Where-Object { ($_.Attributes -band [System.Reflection.MethodAttributes]::PinvokeImpl) -ne 0 })
    $missingSearchAttr = @($pinvokes | Where-Object { $_.GetCustomAttributes([System.Runtime.InteropServices.DefaultDllImportSearchPathsAttribute], $false).Count -eq 0 })
    $manifestTxt = Get-Content (Join-Path $rootDir 'app.manifest') -Raw
    $manifestOk = $manifestTxt.Contains('{4a2f28e3-53b9-4441-ba9c-d69d4a4a6e38}') -and $manifestTxt.Contains('PerMonitorV2') -and $manifestTxt.Contains('longPathAware')
    $cfgOk = Test-Path (Join-Path (Split-Path $mainAsm.Location) 'GamepadTester.exe.config')
    Assert-True ($pinvokes.Count -gt 40 -and $missingSearchAttr.Count -eq 0 -and $manifestOk -and $cfgOk) ('All ' + $pinvokes.Count + ' P/Invokes hardened (System32) + Win8/PerMonitorV2 manifest + config verified')

    # Zero-dependency CoreAudio COM bridge & 31-char WinMM truncation recovery
    $caType = $mainAsm.GetType('GamepadTesterOffline.Backends.CoreAudioBridge')
    $caGet = $caType.GetMethod('GetActiveFriendlyNames', [System.Reflection.BindingFlags]'Static,Public')
    $caRes = $caType.GetMethod('ResolveFullName', [System.Reflection.BindingFlags]'Static,Public')
    $activeOut = $caGet.Invoke($null, @($false))
    $caList = New-Object 'System.Collections.Generic.List[string]'
    $caList.Add('Speakers (USB-C High-Def Audio - Wireless Controller)')
    $caArgs = [object[]]@('Speakers (USB-C High-Def Audio ', $caList.PSObject.BaseObject)
    $resolvedAudio = $caRes.Invoke($null, $caArgs)
    Assert-True (($activeOut -ne $null) -and $resolvedAudio -eq 'Speakers (USB-C High-Def Audio - Wireless Controller)') 'CoreAudioBridge enumerates safely & restores >31-char WinMM controller audio names'

    # Portable Mode (AppPaths) storage resolution tests
    $tmpPortDir = Join-Path $env:TEMP ('gp_port_test_' + [Guid]::NewGuid().ToString('N'))
    $tmpAppDir = Join-Path $env:TEMP ('gp_appdata_test_' + [Guid]::NewGuid().ToString('N'))
    [void](New-Item -ItemType Directory -Path $tmpPortDir -Force)
    [void](New-Item -ItemType Directory -Path $tmpAppDir -Force)
    $isPort = $false
    $resNoFlag = [GamepadTesterOffline.Core.AppPaths]::ResolveDataDirectory($tmpPortDir, $tmpAppDir, [ref]$isPort)
    $okDefault = (-not $isPort) -and ($resNoFlag -eq (Join-Path $tmpAppDir 'GamepadTesterOffline'))
    [System.IO.File]::WriteAllText((Join-Path $tmpPortDir 'portable.flag'), '1')
    $resWithFlag = [GamepadTesterOffline.Core.AppPaths]::ResolveDataDirectory($tmpPortDir, $tmpAppDir, [ref]$isPort)
    $okPortable = $isPort -and ($resWithFlag -eq $tmpPortDir)
    try { [System.IO.Directory]::Delete($tmpPortDir, $true) } catch {}
    try { [System.IO.Directory]::Delete($tmpAppDir, $true) } catch {}
    Assert-True ($okDefault -and $okPortable) 'Core.AppPaths toggles cleanly between %AppData% and Portable Mode (portable.flag)'

    # Core.LocalizationStrings architectural decoupling check
    $locSrc = [System.IO.File]::ReadAllText((Join-Path $rootDir 'Core\LocalizationStrings.cs'))
    $decoupledOk = -not $locSrc.Contains('GamepadTesterOffline.UI')
    [GamepadTesterOffline.Core.LocalizationStrings]::IsPersian = $true
    $faDirect = [GamepadTesterOffline.Core.LocalizationStrings]::Get('hw.rumble')
    [GamepadTesterOffline.Core.LocalizationStrings]::IsPersian = $false
    $enDirect = [GamepadTesterOffline.Core.LocalizationStrings]::Get('hw.rumble')
    Assert-True ($decoupledOk -and $faDirect.Contains('ویبره') -and $enDirect -eq 'Vibration / Rumble') 'Core.LocalizationStrings decoupled from UI namespace'

    # Embedded GZip font compression & Theme.InitializeFonts decompression test
    $vazirRes = $mainAsm.GetManifestResourceStream('GamepadTesterOffline.Fonts.Vazir.ttf')
    $b0 = $vazirRes.ReadByte(); $b1 = $vazirRes.ReadByte(); $vazirRes.Dispose()
    $isGz = ($b0 -eq 0x1F -and $b1 -eq 0x8B)
    $famName = [GamepadTesterOffline.UI.Theme]::EnglishFontFamily
    Assert-True ($isGz -and -not [string]::IsNullOrEmpty($famName)) ('Embedded TTF fonts GZip-compressed & loaded cleanly (' + $famName + ')')

    # AtomicFile crash-safe write/replace & SnapshotTripleBuffer wait-free publish/acquire tests
    $tmpAtom = Join-Path $env:TEMP ('gp_atom_' + [Guid]::NewGuid().ToString('N') + '.txt')
    [GamepadTesterOffline.Core.AtomicFile]::WriteAllText($tmpAtom, 'first-v1', [System.Text.Encoding]::UTF8)
    [GamepadTesterOffline.Core.AtomicFile]::WriteAllText($tmpAtom, 'second-v2', [System.Text.Encoding]::UTF8)
    $atomContent = [System.IO.File]::ReadAllText($tmpAtom)
    try { [System.IO.File]::Delete($tmpAtom) } catch {}
    try { [System.IO.File]::Delete($tmpAtom + '.bak') } catch {}

    $sInit = New-Object GamepadTesterOffline.Models.ControllerSnapshot
    $sInit.DeviceName = 'TripleTest'; $sInit.PacketCount = 1
    $tb = New-Object GamepadTesterOffline.Core.SnapshotTripleBuffer($sInit)
    $sInit.PacketCount = 42; $sInit.LeftStickX = 0.75
    $tb.Publish($sInit)
    $acq1 = $tb.AcquireLatest()
    $acq2 = $tb.AcquireLatest()
    Assert-True ($atomContent.Trim() -eq 'second-v2' -and $acq1.PacketCount -eq 42 -and [object]::ReferenceEquals($acq1, $acq2)) 'Core.AtomicFile safe overwrite & SnapshotTripleBuffer lock-free swap work'

    # SonyFeatureAndOutputHelper stateless packet builders
    $sfType = $mainAsm.GetType('GamepadTesterOffline.Backends.SonyFeatureAndOutputHelper')
    $ds5Info = New-Object GamepadTesterOffline.Models.DetectedDeviceInfo
    $ds5Info.Kind = [GamepadTesterOffline.Models.ControllerKind]::DualSense
    $ds5Info.Transport = [GamepadTesterOffline.Models.ConnectionTransport]::Bluetooth
    $ds5Info.OutputReportLength = 78
    $seqByte = [byte]3
    $btOut = $false
    $mBuildDs5 = $sfType.GetMethod('BuildDualSenseOutputPacket', [System.Reflection.BindingFlags]'Static,Public')
    $ds5Args = [object[]]@($ds5Info.PSObject.BaseObject, $seqByte, [byte]100, [byte]50, [byte]10, [byte]20, [byte]30, [byte]4, [GamepadTesterOffline.Models.AdaptiveTriggerMode]::Weapon, [byte]6, [GamepadTesterOffline.Models.AdaptiveTriggerMode]::Off, [byte]1, $btOut)
    $pktDs5 = $mBuildDs5.Invoke($null, $ds5Args)
    Assert-True ($ds5Args[12] -and $pktDs5.Length -ge 78 -and $pktDs5[0] -eq 0x31 -and $ds5Args[1] -eq 4) 'SonyFeatureAndOutputHelper builds BT DualSense packets with sequence & CRC'

    # Extracted controls view contracts (WindowTitleBarControl, StickLabControl, DiagnosticsTabHost)
    $wtb = New-Object GamepadTesterOffline.UI.WindowTitleBarControl
    $slc = New-Object GamepadTesterOffline.UI.StickLabControl
    $dth = New-Object GamepadTesterOffline.UI.DiagnosticsTabHost
    $viewsOk = ($wtb -is [GamepadTesterOffline.UI.IThemeableView]) -and ($wtb -is [GamepadTesterOffline.UI.ILocalizableView]) `
            -and ($slc -is [GamepadTesterOffline.UI.IThemeableView]) -and ($slc -is [GamepadTesterOffline.UI.ILocalizableView]) `
            -and ($dth -is [GamepadTesterOffline.UI.IThemeableView]) -and ($dth -is [GamepadTesterOffline.UI.ILocalizableView])
    $wtb.ApplyTheme(); $wtb.ApplyLocalization(); $slc.ApplyTheme(); $slc.ApplyLocalization(); $dth.ApplyTheme(); $dth.ApplyLocalization()
    $wtb.Dispose(); $slc.Dispose(); $dth.Dispose()
    Assert-True $viewsOk 'WindowTitleBarControl, StickLabControl & DiagnosticsTabHost implement view contracts cleanly'

    # .NET 4.5 / Win8 IL compatibility + PE32 Win32 GUI/x86/DEP/ASLR header checks
    $rawPe = [System.IO.File]::ReadAllBytes($mainAsm.Location)
    $rawAscii = [System.Text.Encoding]::ASCII.GetString($rawPe)
    $hasPost45 = $rawAscii.Contains('System.ValueTuple') -or $rawAscii.Contains('FormattableStringFactory')
    Assert-True (-not $hasPost45) 'IL binary metadata guard confirms zero .NET 4.6+ / C# 7+ metadata dependencies'

    $peOff = [BitConverter]::ToInt32($rawPe, 0x3C)
    $peSig = [BitConverter]::ToUInt32($rawPe, $peOff)
    $machine = [BitConverter]::ToUInt16($rawPe, $peOff + 4)
    $optOff = $peOff + 24
    $optMagic = [BitConverter]::ToUInt16($rawPe, $optOff)
    $subsystem = [BitConverter]::ToUInt16($rawPe, $optOff + 68)
    $dllChars = [BitConverter]::ToUInt16($rawPe, $optOff + 70)
    $hasAslr = ($dllChars -band 0x0040) -ne 0
    $hasDep = ($dllChars -band 0x0100) -ne 0
    Assert-True ($peSig -eq 0x00004550 -and $machine -eq 0x014C -and $optMagic -eq 0x010B -and $subsystem -eq 2 -and $hasAslr -and $hasDep) ('PE32 x86 Win32 GUI + ASLR + DEP verified (DllChars=0x' + $dllChars.ToString('X4') + ')')

    # OverlappedHidReader interval ring, chatter reset & disposal tests
    $hrType = $mainAsm.GetType('GamepadTesterOffline.Backends.OverlappedHidReader')
    $hr = [Activator]::CreateInstance($hrType, $true)
    $hr.PushInterval(4.0)
    $hr.PushInterval(8.0)
    $hr.PushInterval(0.01)
    $hr.PushInterval(600.0)
    $destArr = New-Object 'double[]' 8
    $cntDrained = $hr.DrainRecentIntervals($destArr)
    $cntAfter = $hr.DrainRecentIntervals($destArr)
    $btnCnt = [GamepadTesterOffline.Core.ButtonChatterEngine]::ButtonCount
    $snapHr = New-Object GamepadTesterOffline.Models.ControllerSnapshot
    $snapHr.HidButtonTested = New-Object 'bool[]' $btnCnt
    $snapHr.HidButtonClicks = New-Object 'int[]' $btnCnt
    $snapHr.HidButtonChatters = New-Object 'int[]' $btnCnt
    $snapHr.HidButtonBounceMs = New-Object 'double[]' $btnCnt
    $hr.RequestDiagnosticReset()
    $hr.UpdateChatter($snapHr, [int64]1000)
    $hr.Dispose()
    Assert-True ($cntDrained -eq 2 -and $destArr[0] -eq 4.0 -and $destArr[1] -eq 8.0 -and $cntAfter -eq 0) 'OverlappedHidReader filters outliers, drains ring & resets chatter safely'

    # Core.AppPaths.CleanupStaleTempFiles removes orphans without touching user data
    $cleanDir = Join-Path $env:TEMP ('gp_clean_' + [Guid]::NewGuid().ToString('N'))
    [void][System.IO.Directory]::CreateDirectory($cleanDir)
    [System.IO.File]::WriteAllText((Join-Path $cleanDir 'orphan.tmp'), 'x')
    [System.IO.File]::WriteAllText((Join-Path $cleanDir 'atomic.bak'), 'y')
    [System.IO.File]::WriteAllText((Join-Path $cleanDir 'settings.json'), '{}')
    [System.IO.File]::WriteAllText((Join-Path $cleanDir 'shop_history.tsv'), 'h')
    $removedTmp = [GamepadTesterOffline.Core.AppPaths]::CleanupStaleTempFiles($cleanDir)
    $keepOk = (Test-Path (Join-Path $cleanDir 'settings.json')) -and (Test-Path (Join-Path $cleanDir 'shop_history.tsv')) -and (-not (Test-Path (Join-Path $cleanDir 'orphan.tmp'))) -and (-not (Test-Path (Join-Path $cleanDir 'atomic.bak')))
    try { [System.IO.Directory]::Delete($cleanDir, $true) } catch {}
    Assert-True ($removedTmp -eq 2 -and $keepOk) 'Core.AppPaths.CleanupStaleTempFiles deletes .tmp/.bak and preserves .json/.tsv'

    # Theme.ApplyColorTheme(0..4) palette table integrity check
    $themeOk = $true
    for ($ti = 0; $ti -lt 5; $ti++) {
        [GamepadTesterOffline.UI.Theme]::ApplyColorTheme($ti)
        if ([GamepadTesterOffline.UI.Theme]::ColorThemeIndex -ne $ti) { $themeOk = $false }
        if ([GamepadTesterOffline.UI.Theme]::IsLightTheme -ne ($ti -eq 4)) { $themeOk = $false }
        if ([GamepadTesterOffline.UI.Theme]::BgWindow.ToArgb() -eq [GamepadTesterOffline.UI.Theme]::TextPrimary.ToArgb()) { $themeOk = $false }
        if ([GamepadTesterOffline.UI.Theme]::AccentBlue.A -ne 255) { $themeOk = $false }
    }
    [GamepadTesterOffline.UI.Theme]::ApplyColorTheme(0)
    Assert-True $themeOk 'Theme.ApplyColorTheme(0..4) palette table provides valid contrast & accents'

    # Csproj source completeness check (every .cs in repo registered in .csproj and vice versa)
    [xml]$csProj = Get-Content (Join-Path $rootDir 'GamepadTesterOffline.csproj')
    $nsMgr = New-Object System.Xml.XmlNamespaceManager($csProj.NameTable)
    $nsMgr.AddNamespace('m', 'http://schemas.microsoft.com/developer/msbuild/2003')
    $projFiles = @($csProj.SelectNodes('//m:Compile/@Include', $nsMgr) | ForEach-Object { $_.Value })
    $diskFiles = @(Get-ChildItem -Path $rootDir -Recurse -Filter *.cs | Where-Object { $_.FullName -notmatch '\\(dist|obj|bin)\\' } | ForEach-Object { $_.FullName.Substring($rootDir.Length + 1) })
    $missingInProj = @($diskFiles | Where-Object { $projFiles -notcontains $_ })
    $missingOnDisk = @($projFiles | Where-Object { $diskFiles -notcontains $_ })
    Assert-True ($missingInProj.Count -eq 0 -and $missingOnDisk.Count -eq 0) ('All ' + $diskFiles.Count + ' C# sources synced cleanly with GamepadTesterOffline.csproj')

    # app.manifest XML OS compatibility + ReportExporter HTML encoding + UI x86 label removal check
    [xml]$manXml = Get-Content (Join-Path $rootDir 'app.manifest')
    $manText = $manXml.OuterXml
    $hasWin78 = $manText.Contains('35138b9a-5d96-4fbd-8e2d-a2440225f93a') -and $manText.Contains('4a2f28e3-53b9-4441-ba9c-d69d4a4a6e38') -and $manText.Contains('PerMonitorV2')
    $xssSnap = New-Object GamepadTesterOffline.Models.ControllerSnapshot
    $xssSnap.DeviceName = 'Pad <script> & "Test"'
    $xssRep = New-Object GamepadTesterOffline.Backends.ReportExportData
    $xssRep.Snapshot = $xssSnap
    $htmlOut = [GamepadTesterOffline.Backends.ReportExporter]::BuildHtmlReport($xssRep)
    $htmlEscOk = $htmlOut.Contains('&lt;script&gt; &amp; &quot;Test&quot;') -and (-not $htmlOut.Contains('<script>'))
    $wtbSrc = [System.IO.File]::ReadAllText((Join-Path $rootDir 'UI\WindowTitleBarControl.cs'))
    $noUiX86 = (-not $wtbSrc.Contains('x86')) -and (-not $mainFormTest.Text.Contains('x86'))
    $noUiOffline = (-not $mainFormTest.Text.Contains('Offline')) -and (-not [GamepadTesterOffline.Core.LocalizationStrings]::Get('win.caption').Contains('Offline'))
    Assert-True ($hasWin78 -and $htmlEscOk -and $noUiX86 -and $noUiOffline) 'Manifest OS tags, HTML XSS encoding & clean UI labels without x86/Offline verified'

    # Responsive bounds check at compact 860x620 and fullscreen 1900x1020
    $hdrBarTest = $mainFormTest.GetType().GetField('_headerBar', $mfFlags).GetValue($mainFormTest)
    $mainFormTest.Size = New-Object System.Drawing.Size(860, 620)
    $mainFormTest.PerformLayout()
    $hdrBarTest.Width = $mainFormTest.ClientSize.Width
    $hdrBarTest.LayoutHeader()
    $cmb = $hdrBarTest.CmbDevices
    $refBtn = $hdrBarTest.BtnRefresh
    $expBtn = $hdrBarTest.BtnExport
    $shotBtn = $hdrBarTest.BtnShot
    $rateBdg = $hdrBarTest.LblRateBadge
    $compactNoOverlap = ($cmb.Right -lt $refBtn.Left) -and ($refBtn.Right -lt $expBtn.Left) -and ($rateBdg.Right -lt $shotBtn.Left)
    $mainFormTest.Size = New-Object System.Drawing.Size(1900, 1020)
    $mainFormTest.PerformLayout()
    $hdrBarTest.Width = $mainFormTest.ClientSize.Width
    $hdrBarTest.LayoutHeader()
    $wideNoOverlap = ($cmb.Right -lt $refBtn.Left) -and ($refBtn.Right -lt $hdrBarTest.LblConnBadge.Left)
    Assert-True ($compactNoOverlap -and $wideNoOverlap) 'HeaderBarControl layout zero overlap across compact (860x620) & wide (1900x1020) viewports'

    # AudioTester.ComputePcmPeak, AppSettings MAC profile cap, AtomicFile zero .bak leftover & version sync
    $pcmBytes = New-Object 'byte[]' 4
    $pcmBytes[0] = 0xE0; $pcmBytes[1] = 0x2E # 12000 == 0.5f
    $pcmBytes[2] = 0x00; $pcmBytes[3] = 0x00
    $peakHalf = [GamepadTesterOffline.Backends.AudioTester]::ComputePcmPeak($pcmBytes, 4)
    $pcmClip = [byte[]]@(0x00, 0x80) # -32768 -> 1.0f
    $peakClip = [GamepadTesterOffline.Backends.AudioTester]::ComputePcmPeak($pcmClip, 2)

    $capSet = New-Object GamepadTesterOffline.Backends.AppSettings
    for ($mi = 0; $mi -lt 205; $mi++) {
        $capSet.SetDeadzoneForMac(('AA:BB:CC:DD:{0:X2}:{1:X2}' -f ($mi -shr 8), ($mi -band 0xFF)), 7)
    }

    $tmpBakChk = Join-Path $env:TEMP ('gp_nobak_' + [Guid]::NewGuid().ToString('N') + '.txt')
    [GamepadTesterOffline.Core.AtomicFile]::WriteAllText($tmpBakChk, 'v1', [System.Text.Encoding]::UTF8)
    [GamepadTesterOffline.Core.AtomicFile]::WriteAllText($tmpBakChk, 'v2', [System.Text.Encoding]::UTF8)
    $noLeftoverBak = -not (Test-Path ($tmpBakChk + '.bak'))
    try { [System.IO.File]::Delete($tmpBakChk) } catch {}

    $fvi = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($mainAsm.Location)
    $aiSrc = [System.IO.File]::ReadAllText((Join-Path $rootDir 'Properties\AssemblyInfo.cs'))
    $verMatch = [regex]::Match($aiSrc, 'AssemblyVersion\("([^"]+)"\)').Groups[1].Value
    $snXbox = New-Object GamepadTesterOffline.Models.ControllerSnapshot; $snXbox.Kind = [GamepadTesterOffline.Models.ControllerKind]::XInput
    $snSw   = New-Object GamepadTesterOffline.Models.ControllerSnapshot; $snSw.Kind   = [GamepadTesterOffline.Models.ControllerKind]::SwitchPro
    Assert-True (([Math]::Abs($peakHalf - 0.5) -lt 0.01) -and ([Math]::Abs($peakClip - 1.0) -lt 0.01) -and ($capSet.MacProfiles.Count -eq 200) -and $noLeftoverBak -and ($fvi.FileVersion -eq $verMatch) -and ($snXbox.LeftTriggerLabel -eq 'LT') -and ($snSw.RightTriggerLabel -eq 'ZR')) 'AudioTester.ComputePcmPeak, MAC cap (200), clean AtomicFile swap, EXE version & model trigger labels verified'

    # OS & hardware compatibility: RtlGetVersion SystemCaps, WinMM dynamic range calibration, HID signed/Simulation normalization & 4/8-way Hat
    [GamepadTesterOffline.Core.SystemCaps]::SyncPowerProfile()
    [GamepadTesterOffline.Core.SystemCaps]::RefreshDisplayMetrics()
    $osMaj = [GamepadTesterOffline.Core.SystemCaps]::OsMajor
    $recUi = [GamepadTesterOffline.Core.SystemCaps]::GetRecommendedUiIntervalMs($false, $true)

    $wmType = $mainAsm.GetType('GamepadTesterOffline.Backends.WinMmPoller')
    $mNormRange = $wmType.GetMethod('NormalizeRange', [System.Reflection.BindingFlags]'Static,NonPublic,Public')
    $wm8Min = $mNormRange.Invoke($null, @([uint32]0, [uint32]0, [uint32]255))
    $wm8Max = $mNormRange.Invoke($null, @([uint32]255, [uint32]0, [uint32]255))
    $wm12Mid = $mNormRange.Invoke($null, @([uint32]2047, [uint32]0, [uint32]4095))
    $wm16Max = $mNormRange.Invoke($null, @([uint32]65535, [uint32]0, [uint32]65535))

    $ghType = $mainAsm.GetType('GamepadTesterOffline.Backends.GenericHidController')
    $mNormLog = $ghType.GetMethod('NormalizeLogicalValue', [System.Reflection.BindingFlags]'Static,NonPublic,Public')
    $rawOut = [byte]0
    # Signed 8-bit trigger -128..127 with raw = 0xFF (-1 -> ~0.50) and 0x80 (-128 -> 0.0)
    $trigArgs1 = [object[]]@([uint32]0xFF, [int]-128, [int]127, [uint16]8, $false, $rawOut)
    $trigMid = $mNormLog.Invoke($null, $trigArgs1)
    $trigArgs2 = [object[]]@([uint32]0x80, [int]-128, [int]127, [uint16]8, $false, $rawOut)
    $trigMin = $mNormLog.Invoke($null, $trigArgs2)
    # Unsigned 10-bit stick 0..1023 max -> +1.0
    $axArgs = [object[]]@([uint32]1023, [int]0, [int]1023, [uint16]10, $true, $rawOut)
    $axMax = $mNormLog.Invoke($null, $axArgs)

    $mHat = $ghType.GetMethod('MapHatStep', [System.Reflection.BindingFlags]'Static,NonPublic,Public')
    $hat4Btn = New-Object GamepadTesterOffline.Models.ButtonStates
    $hatArgs4 = [object[]]@([int]1, [int]4, $hat4Btn) # 4-way step 1 = Right
    [void]$mHat.Invoke($null, $hatArgs4)
    $hat4Ok = $hatArgs4[2].DPadRight -and (-not $hatArgs4[2].DPadUp) -and (-not $hatArgs4[2].DPadDown)
    $hat8Btn = New-Object GamepadTesterOffline.Models.ButtonStates
    $hatArgs8 = [object[]]@([int]3, [int]8, $hat8Btn) # 8-way step 3 = Down-Right
    [void]$mHat.Invoke($null, $hatArgs8)
    $hat8Ok = $hatArgs8[2].DPadDown -and $hatArgs8[2].DPadRight -and (-not $hatArgs8[2].DPadLeft)

    Assert-True (($osMaj -ge 6) -and ($recUi -ge 10 -and $recUi -le 20) -and ($wm8Min -eq -1.0) -and ($wm8Max -eq 1.0) -and ([Math]::Abs($wm12Mid) -lt 0.01) -and ($wm16Max -eq 1.0) -and ($trigMin -eq 0.0) -and ([Math]::Abs($trigMid - 0.5) -lt 0.02) -and ($axMax -eq 1.0) -and $hat4Ok -and $hat8Ok) 'SystemCaps (RtlGetVersion/power), WinMM 8/12/16-bit calibration, HID signed triggers & 4/8-way Hat verified'

    # AppSettings dependency-free JSON serializer round-trip + SystemCaps NoInlining guard
    $jsSet = New-Object GamepadTesterOffline.Backends.AppSettings
    $jsSet.IsPersian = $true
    $jsSet.ColorThemeIndex = 2
    $jsSet.DeadzonePercent = 11
    $jsSet.LastDeviceName = 'DualSense "Pro" \USB'
    $jsSet.SetDeadzoneForMac('11:22:33:44:55:66', 14)
    $mSer = $jsSet.GetType().GetMethod('SerializeJson', [System.Reflection.BindingFlags]'Instance,NonPublic,Public')
    $mParse = $jsSet.GetType().GetMethod('ParseSettingsJson', [System.Reflection.BindingFlags]'Static,NonPublic,Public')
    $rawJson = $mSer.Invoke($jsSet, @())
    $parsedSet = $mParse.Invoke($null, @($rawJson))
    $macDzOut = 0
    $macFound = $parsedSet.GetDeadzoneForMac('11:22:33:44:55:66', [ref]$macDzOut)

    $scType = $mainAsm.GetType('GamepadTesterOffline.Core.SystemCaps')
    $mWin10 = $scType.GetMethod('TryWin10DpiAwareness', [System.Reflection.BindingFlags]'Static,NonPublic')
    $mWin81 = $scType.GetMethod('TryWin81DpiAwareness', [System.Reflection.BindingFlags]'Static,NonPublic')
    $noInlineOk = (($mWin10.MethodImplementationFlags -band [System.Reflection.MethodImplAttributes]::NoInlining) -ne 0) -and (($mWin81.MethodImplementationFlags -band [System.Reflection.MethodImplAttributes]::NoInlining) -ne 0)
    Assert-True ($parsedSet.IsPersian -and $parsedSet.ColorThemeIndex -eq 2 -and $parsedSet.LastDeviceName -eq 'DualSense "Pro" \USB' -and $macFound -and $macDzOut -eq 14 -and $noInlineOk) 'Dependency-free AppSettings JSON round-trip & Win10/Win8.1 NoInlining JIT guards verified'

    # AlertBannerControl, TelemetryCoordinator exclusive-lock alert, ControllerCanvas shell cache & Ctrl+1..4 shortcuts
    $abCtrl = New-Object GamepadTesterOffline.UI.AlertBannerControl
    $abCtrl.Size = New-Object System.Drawing.Size(700, 30)
    $abCtrl.ShowAlert('Steam Input Lock', $false, 0)
    $abShownOk = $abCtrl.Visible -and $abCtrl.CurrentMessage -eq 'Steam Input Lock' -and (-not $abCtrl.IsErrorBanner)
    $abCtrl.Dismiss()
    $abHideOk = (-not $abCtrl.Visible) -and ($abCtrl.CurrentMessage -eq '')
    $abCtrl.Dispose()

    $mf2 = New-Object GamepadTesterOffline.MainForm
    try {
        $roSnap = New-Object GamepadTesterOffline.Models.ControllerSnapshot
        $roSnap.Connected = $true; $roSnap.PacketCount = 5; $roSnap.IsReadOnlyMode = $true; $roSnap.InterferenceWarning = 'Steam Input'; $roSnap.DeviceId = 'HID_RO_1'
        $telObj = $mf2.GetType().GetField('_telemetry', $mfFlags).GetValue($mf2)
        $bannerTest = $mf2.GetType().GetField('_alertBanner', $mfFlags).GetValue($mf2)
        $bannerTest.Dismiss()
        $telObj.ResetWarningMemory()
        $telObj.ProcessFrame($roSnap, $null, 0, 0, [System.Drawing.Color]::Cyan, [byte]0, [byte]0)
        $roAlertOk = $bannerTest.CurrentMessage.Contains('Steam Input') -and (-not $bannerTest.IsErrorBanner)
        $bannerTest.Dismiss()
        $roClearOk = ($bannerTest.CurrentMessage -eq '')

        $ccTest = New-Object GamepadTesterOffline.UI.ControllerCanvas
        $ccTest.Is3DMode = $false
        $ccTest.Size = New-Object System.Drawing.Size(500, 340)
        $ccBmp1 = New-Object System.Drawing.Bitmap(500, 340)
        $ccTest.DrawToBitmap($ccBmp1, (New-Object System.Drawing.Rectangle(0, 0, 500, 340)))
        $shellField = $ccTest.GetType().GetField('_shellBmp', [System.Reflection.BindingFlags]'Instance,NonPublic')
        $sb1 = $shellField.GetValue($ccTest)
        $ccTest.DrawToBitmap($ccBmp1, (New-Object System.Drawing.Rectangle(0, 0, 500, 340)))
        $sb2 = $shellField.GetValue($ccTest)
        $ccBmp1.Dispose()
        $ccTest.Dispose()
        $shellReused = ($sb1 -ne $null) -and [object]::ReferenceEquals($sb1, $sb2)

        $mCmdKey = $mf2.GetType().GetMethod('ProcessCmdKey', [System.Reflection.BindingFlags]'Instance,NonPublic')
        $wmMsg = New-Object System.Windows.Forms.Message
        $cmdArgs1 = [object[]]@($wmMsg, [System.Windows.Forms.Keys]([int][System.Windows.Forms.Keys]::Control -bor [int][System.Windows.Forms.Keys]::D3))
        [void]$mCmdKey.Invoke($mf2, $cmdArgs1)
        $tabAfterKey = $mf2.GetType().GetField('_activeTab', $mfFlags).GetValue($mf2)
        $cmdArgs2 = [object[]]@($wmMsg, [System.Windows.Forms.Keys]([int][System.Windows.Forms.Keys]::Control -bor [int][System.Windows.Forms.Keys]::D1))
        [void]$mCmdKey.Invoke($mf2, $cmdArgs2)
        $tabBackKey = $mf2.GetType().GetField('_activeTab', $mfFlags).GetValue($mf2)
    } finally {
        $mf2.Dispose()
    }

    Assert-True ($abShownOk -and $abHideOk -and $roAlertOk -and $roClearOk -and $shellReused -and $tabAfterKey -eq 2 -and $tabBackKey -eq 0) ('AlertBanner, TelemetryCoordinator exclusive-lock hint, ControllerCanvas shell bitmap reuse & Ctrl+1..4 shortcuts verified (ro=' + $roAlertOk + ',sh=' + $shellReused + ',t=' + $tabAfterKey + '/' + $tabBackKey + ')')

    # Architecture layering check (Backends free of System.Windows.Forms / UI), reusable Sony buffers, GamepadIconRenderer & TouchAndImuControl Tare
    $backendFiles = Get-ChildItem (Join-Path $rootDir 'Backends') -Filter *.cs
    $uiLeakFiles = @($backendFiles | Where-Object { $t = [System.IO.File]::ReadAllText($_.FullName); $t.Contains('System.Windows.Forms') -or $t.Contains('GamepadTesterOffline.UI') })

    $reuseBuf = New-Object 'byte[]' 128
    $fillArgs = [object[]]@($ds5Info.PSObject.BaseObject, $reuseBuf.PSObject.BaseObject, $seqByte, [byte]200, [byte]150, [byte]10, [byte]20, [byte]30, [byte]4, [GamepadTesterOffline.Models.AdaptiveTriggerMode]::Off, [byte]1, [GamepadTesterOffline.Models.AdaptiveTriggerMode]::Off, [byte]1, $btOut)
    $mFillDs5 = $sfType.GetMethod('FillDualSenseOutputPacket', [System.Reflection.BindingFlags]'Static,Public')
    $fillLen = $mFillDs5.Invoke($null, $fillArgs)

    $tmpHtmlRep = Join-Path $env:TEMP ('gp_rep_' + [Guid]::NewGuid().ToString('N') + '.html')
    [GamepadTesterOffline.Backends.ReportExporter]::WriteReportToPath($tmpHtmlRep, $xssRep)
    $repWrittenOk = (Test-Path $tmpHtmlRep) -and ([System.IO.File]::ReadAllText($tmpHtmlRep).Contains('&lt;script&gt;'))
    try { [System.IO.File]::Delete($tmpHtmlRep) } catch {}

    $giType = $mainAsm.GetType('GamepadTesterOffline.UI.GamepadIconRenderer')
    $mInfer = $giType.GetMethod('InferKind', [System.Reflection.BindingFlags]'Static,Public')
    $kPs5 = $mInfer.Invoke($null, @('DualSense Wireless Controller'))
    $kXb  = $mInfer.Invoke($null, @('Xbox / XInput Controller #1'))
    $kSw  = $mInfer.Invoke($null, @('Switch Pro Controller'))
    $mDrawMini = $giType.GetMethod('DrawMiniGamepad', [System.Reflection.BindingFlags]'Static,Public')
    $mDrawLogo = $giType.GetMethod('DrawAppLogoGamepad', [System.Reflection.BindingFlags]'Static,Public')
    $icoBmp = New-Object System.Drawing.Bitmap(48, 32)
    $icoG = [System.Drawing.Graphics]::FromImage($icoBmp)
    $rf1 = (New-Object System.Drawing.RectangleF(0, 0, 24, 16)).PSObject.BaseObject
    $rf2 = (New-Object System.Drawing.RectangleF(24, 0, 18, 12)).PSObject.BaseObject
    $mDrawLogo.Invoke($null, [object[]]@($icoG.PSObject.BaseObject, $rf1))
    $mDrawMini.Invoke($null, [object[]]@($icoG.PSObject.BaseObject, $rf2, $kXb.PSObject.BaseObject, ([System.Drawing.Color]::LimeGreen).PSObject.BaseObject, $true))
    $icoG.Dispose(); $icoBmp.Dispose()

    $tic = New-Object GamepadTesterOffline.UI.TouchAndImuControl
    $tic.Size = New-Object System.Drawing.Size(420, 240)
    $script:tareFired = $false
    $tic.add_RequestTareSensors({ $script:tareFired = $true })
    $tic.TareSensors()
    $ticBmp = New-Object System.Drawing.Bitmap(420, 240)
    $tic.DrawToBitmap($ticBmp, (New-Object System.Drawing.Rectangle(0, 0, 420, 240)))
    $ticBmp.Dispose(); $tic.Dispose()

    $mf3 = New-Object GamepadTesterOffline.MainForm
    try {
        $mCmdKey3 = $mf3.GetType().GetMethod('ProcessCmdKey', [System.Reflection.BindingFlags]'Instance,NonPublic')
        $wmF1 = New-Object System.Windows.Forms.Message
        [void]$mCmdKey3.Invoke($mf3, @([object[]]@($wmF1, [System.Windows.Forms.Keys]::F1)))
        $bannerF1 = $mf3.GetType().GetField('_alertBanner', $mfFlags).GetValue($mf3)
        $f1HelpOk = $bannerF1.CurrentMessage.Contains('F5') -and $bannerF1.CurrentMessage.Contains('F12')
    } finally {
        $mf3.Dispose()
    }

    Assert-True (($uiLeakFiles.Count -eq 0) -and ($fillLen -ge 78) -and ($reuseBuf[0] -eq 0x31) -and $repWrittenOk -and ($kPs5 -eq [GamepadTesterOffline.Models.ControllerKind]::DualSense) -and ($kXb -eq [GamepadTesterOffline.Models.ControllerKind]::XInput) -and ($kSw -eq [GamepadTesterOffline.Models.ControllerKind]::SwitchPro) -and $script:tareFired -and $f1HelpOk) 'Backends decoupled from WinForms/UI, reusable Sony buffer, realistic GamepadIconRenderer, Tare IMU & F1 shortcuts verified'

    # 3D Quaternion Gyro Orientation + Offline WebGL Three.js/WebView2 Assets + 2D Fallback Canvas + WinUI 3 Fluent 2 themes
    $ori = New-Object GamepadTesterOffline.Core.Controller3DOrientation
    $ori.Update(0.0, 0.0, 0.0, 0.0, 1.0, 0.0, 0.0)
    $initOk = $ori.IsInitialized
    $ori.Update(120.0, 0.0, 45.0, 0.0, 1.0, 0.0, 0.04)
    $ori.Update(120.0, 0.0, 45.0, 0.0, 1.0, 0.0, 0.08)
    $qAfter = $ori.Orientation
    $qMoved = ([Math]::Abs($qAfter.X) + [Math]::Abs($qAfter.Y) + [Math]::Abs($qAfter.Z)) -gt 0.02
    $ori.RecenterHeading()
    $ori.Reset()

    $distDir = Join-Path $rootDir 'dist'
    $a3dDir = Join-Path $distDir 'Assets3D'
    $assets3DOk = (Test-Path (Join-Path $a3dDir 'viewer.html')) -and
                  (Test-Path (Join-Path $a3dDir 'dualsense-animated.glb')) -and
                  (Test-Path (Join-Path $a3dDir 'xbox-elite-animated.gltf')) -and
                  (Test-Path (Join-Path $a3dDir 'xbox-elite-animated.bin')) -and
                  (Test-Path (Join-Path $a3dDir 'vendor\three.module.min.js')) -and
                  (Test-Path (Join-Path $a3dDir 'vendor\GLTFLoader.js')) -and
                  (Test-Path (Join-Path $a3dDir 'vendor\OrbitControls.js')) -and
                  (Test-Path (Join-Path $a3dDir 'vendor\utils\BufferGeometryUtils.js')) -and
                  (Test-Path (Join-Path $distDir 'Microsoft.Web.WebView2.Core.dll')) -and
                  (Test-Path (Join-Path $distDir 'Microsoft.Web.WebView2.WinForms.dll')) -and
                  (Test-Path (Join-Path $distDir 'WebView2Loader.dll'))

    $cc3d = New-Object GamepadTesterOffline.UI.ControllerCanvas
    $cc3d.Size = New-Object System.Drawing.Size(560, 380)
    $cc3d.Is3DMode = $false
    $bmp3d = New-Object System.Drawing.Bitmap(560, 380)
    $kinds3d = @(
        [GamepadTesterOffline.Models.ControllerKind]::DualSense,
        [GamepadTesterOffline.Models.ControllerKind]::DualSenseEdge,
        [GamepadTesterOffline.Models.ControllerKind]::DualShock4,
        [GamepadTesterOffline.Models.ControllerKind]::XInput,
        [GamepadTesterOffline.Models.ControllerKind]::SwitchPro
    )
    foreach ($kd in $kinds3d) {
        $sn3d = New-Object GamepadTesterOffline.Models.ControllerSnapshot
        $sn3d.Connected = $true; $sn3d.Kind = $kd; $sn3d.HasIMU = $true
        $sn3d.AccelZ = -8192; $sn3d.GyroX = 900; $sn3d.L2 = 0.65; $sn3d.LeftStickX = 0.6; $sn3d.LeftStickY = -0.4
        $sn3d.Buttons.Cross = $true; $sn3d.Buttons.DPadUp = $true
        $cc3d.UpdateState($sn3d, [System.Drawing.Color]::DodgerBlue, 80, 120)
        $cc3d.DrawToBitmap($bmp3d, (New-Object System.Drawing.Rectangle(0, 0, 560, 380)))
    }
    $cc3d.Recenter3D()
    $bmp3d.Dispose(); $cc3d.Dispose()

    [GamepadTesterOffline.Core.LocalizationStrings]::IsPersian = $false
    [GamepadTesterOffline.UI.Theme]::ApplyColorTheme(0); $t0Name = [GamepadTesterOffline.UI.Theme]::GetThemeName()
    [GamepadTesterOffline.UI.Theme]::ApplyColorTheme(4); $t4Name = [GamepadTesterOffline.UI.Theme]::GetThemeName()
    [GamepadTesterOffline.UI.Theme]::ApplyColorTheme(3)
    Assert-True ($initOk -and $qMoved -and (-not $ori.IsInitialized) -and $assets3DOk -and ($t0Name -eq 'Fluent Dark') -and ($t4Name -eq 'Fluent Light')) 'Core.Controller3DOrientation gyro fusion, offline GLB/GLTF + WebView2 3D assets, 2D fallback & WinUI 3 Fluent 2 themes verified'

    # Polling jitter/stddev, stick micro-drift EMA, CreditsForm render & offline viewer.html integrity
    $pme = New-Object GamepadTesterOffline.Core.PollingMetricsEngine
    $pme.PushInterval(4.0); $pme.PushInterval(4.0); $pme.PushInterval(8.0); $pme.PushInterval(4.0)
    $jitterOk = ($pme.StdDevMs -gt 1.0) -and ($pme.JitterMs -ge 4.0)

    $sme = New-Object GamepadTesterOffline.Core.StickMetricsEngine
    for ($i = 0; $i -lt 25; $i++) { $sme.UpdateStick(0.08, 0.0, 138, 128, $false, $false) }
    $emaOk = ($sme.SmoothedRestOffset -gt 0.06) -and ($sme.SmoothedRestOffset -lt 0.10)

    $cf = New-Object GamepadTesterOffline.UI.CreditsForm
    $cfBmp = New-Object System.Drawing.Bitmap($cf.Width, $cf.Height)
    $cf.DrawToBitmap($cfBmp, (New-Object System.Drawing.Rectangle(0, 0, $cf.Width, $cf.Height)))
    $cfBmp.Dispose(); $cf.Dispose()

    $vhTxt = [System.IO.File]::ReadAllText((Join-Path $a3dDir 'viewer.html'))
    $vhOfflineOk = (-not ($vhTxt -match 'https?://')) -and $vhTxt.Contains('PMREMGenerator') -and $vhTxt.Contains('setActive') -and (-not $vhTxt.Contains('creditLine'))
    Assert-True ($jitterOk -and $emaOk -and $vhOfflineOk) 'Polling Jitter/StdDev, stick EMA micro-drift, CreditsForm render & offline viewer.html integrity verified'
}
finally {
    foreach ($f in $filesToBackup) {
        $fp = Join-Path $appDir $f
        if ($backups.ContainsKey($f)) {
            [System.IO.File]::WriteAllBytes($fp, $backups[$f])
        } elseif (Test-Path $fp) {
            Remove-Item $fp -Force -ErrorAction SilentlyContinue
        }
    }
}

Write-Output ("SUMMARY: " + $passed + " passed, " + $failed + " failed")
if ($failed -gt 0) { exit 1 }
