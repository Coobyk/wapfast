# Installs, updates and removes WapFast's Windows packages on a CI runner,
# with stand-in program files: the Inno Setup and Fluent installers, the MSI
# taking each over (as the updater runs it, and by hand), an MSI update, and
# uninstalling with WapFast running and then without.
#
#   pwsh packaging/windows/test-installer.ps1
#
# Needs Inno Setup 6, WiX 5 with WixToolset.Util.wixext, Ruby, and Rust. Run
# from the repository root. Changes the current user's WapFast install.

$ErrorActionPreference = "Stop"
$root = Join-Path $env:RUNNER_TEMP "wapfast-installer-test"
Remove-Item -Recurse -Force $root -ErrorAction SilentlyContinue
New-Item -ItemType Directory $root | Out-Null

$innoKey = "HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{F2512314-384A-4002-9933-AB840FD01639}_is1"
$startMenu = Join-Path ([Environment]::GetFolderPath("Programs")) "WapFast.lnk"
$desktop = Join-Path ([Environment]::GetFolderPath("Desktop")) "WapFast.lnk"
$defaultFolder = Join-Path $env:LOCALAPPDATA "Programs\WapFast"

function Check($condition, $what) {
  if (-not $condition) { throw "FAILED: $what" }
  Write-Host "ok: $what"
}

# Program files without a version resource, dated before their install as a
# release build is, which is what keeps Windows Installer from replacing them
# unless the package says to.
function Payload($version) {
  $dir = Join-Path $root "payload-$version"
  New-Item -ItemType Directory -Force $dir | Out-Null
  Set-Content -NoNewline -Path (Join-Path $dir "wapfast.exe") -Value "wapfast.exe $version"
  Copy-Item README.md, LICENSE, THIRD-PARTY-NOTICES.md, packaging\windows\wapfast-installer.txt $dir
  Get-ChildItem $dir | ForEach-Object { $_.LastWriteTime = (Get-Date).AddDays(-30) }
  $dir
}

function Inno($version, $arguments) {
  $iscc = (Get-Command iscc -ErrorAction SilentlyContinue).Source
  if (-not $iscc) { $iscc = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" }
  $publish = Payload "inno-$version"
  & $iscc /Q "/DVersion=$version" /DArch=x86_64 "/DPublishDir=$publish" `
    "/DOutputDir=$root" packaging\windows\wapfast.iss
  if ($LASTEXITCODE -ne 0) { throw "ISCC failed" }
  $setup = Join-Path $root "wapfast-v$version-x86_64-pc-windows-msvc-setup.exe"
  $process = Start-Process $setup -ArgumentList $arguments -Wait -PassThru
  Check ($process.ExitCode -eq 0) "Inno Setup $version installs"
}

function Fluent($version, $arguments) {
  cargo build --release --locked --manifest-path packaging\windows\installer\Cargo.toml
  if ($LASTEXITCODE -ne 0) { throw "installer crate build failed" }
  $installerBin = "packaging/windows/installer/target/release"
  $publish = Payload "fluent-$version"
  $manifest = [ordered]@{
    app_name = "WapFast"
    version = $version
    install_dir_name = "WapFast"
    entry_exe = "wapfast.exe"
    shortcut_name = "WapFast"
    uninstall_key = "{F2512314-384A-4002-9933-AB840FD01639}_is1"
  }
  $manifestPath = Join-Path $root "fluent-manifest.json"
  [System.IO.File]::WriteAllText($manifestPath, ($manifest | ConvertTo-Json -Depth 4))
  $setup = Join-Path $root "wapfast-fluent-v$version-setup.exe"
  & "$installerBin/wapfast-packer.exe" --stub "$installerBin/wapfast-setup.exe" --source $publish --out $setup --manifest $manifestPath
  if ($LASTEXITCODE -ne 0) { throw "wapfast-packer failed" }
  $process = Start-Process $setup -ArgumentList $arguments -Wait -PassThru
  Check ($process.ExitCode -eq 0) "the Fluent setup $version installs"
}

function Msi($version, $arch = "x64") {
  $package = Join-Path $root "wapfast-$version-$arch.msi"
  ruby packaging\windows\msi.rb (Payload "msi-$version-$arch") $package $version $arch | Out-Host
  if ($LASTEXITCODE -ne 0) { throw "MSI build failed" }
  $package
}

function Msiexec($arguments) {
  $log = Join-Path $root "msiexec-$([guid]::NewGuid()).log"
  $script:lastLog = $log
  $process = Start-Process msiexec.exe -ArgumentList "$arguments /l*v `"$log`"" -Wait -PassThru
  if ($process.ExitCode -notin 0, 3010) {
    Get-Content $log -Tail 60 -ErrorAction SilentlyContinue | Write-Host
  }
  $process.ExitCode
}

function Program($folder) {
  Get-Content -Raw (Join-Path $folder "wapfast.exe")
}

# What Settings > Apps lists for WapFast: the MSI installs Windows Installer
# knows by WapFast's UpgradeCode, and the Inno Setup entry.
function Entries {
  $installer = New-Object -ComObject WindowsInstaller.Installer
  $products = $installer.GetType().InvokeMember("RelatedProducts", "GetProperty", $null, $installer,
    @("{AC7FEAEC-54FA-4A71-95A5-532EE484B6A9}"))
  $count = @($products).Count
  if (Test-Path $innoKey) { $count += 1 }
  $count
}

# 1. The Inno Setup installer, with its desktop shortcut.
Inno "0.18.0" "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CURRENTUSER /TASKS=desktopicon"
Check (Test-Path (Join-Path $defaultFolder "unins000.exe")) "Inno installs its uninstaller"
Check (Test-Path $innoKey) "Inno registers in Settings > Apps"
Check (Test-Path $desktop) "Inno makes the desktop shortcut"
Check (-not (Test-Path (Join-Path $defaultFolder "fastsapp.exe"))) "Inno no longer installs a copy for old updaters"

# 2. The MSI, run the way the updater runs it.
$v1 = Msi "0.18.1"
$code = Msiexec "/i `"$v1`" /qn /norestart INSTALLFOLDER=`"$defaultFolder`""
Check ($code -in 0, 3010) "the MSI takes over the Inno install ($code)"
Check ((Program $defaultFolder) -eq "wapfast.exe msi-0.18.1-x64") "the program is replaced"
Check (Test-Path (Join-Path $defaultFolder "wapfast-installer.txt")) "the installer marker is in place"
Check (-not (Test-Path (Join-Path $defaultFolder "unins000.exe"))) "Inno's uninstaller is gone"
Check (-not (Test-Path (Join-Path $defaultFolder "unins000.dat"))) "Inno's uninstall log is gone"
Check (-not (Test-Path $innoKey)) "Inno's Settings > Apps entry is gone"
Check (-not (Test-Path (Join-Path $defaultFolder "fastsapp.exe"))) "the copy kept for old updaters is gone"
Check ((Entries) -eq 1) "Settings > Apps lists WapFast once"
Check (Test-Path $startMenu) "the Start menu shortcut is there"
Check (Test-Path $desktop) "the desktop shortcut is kept"

# 3. An MSI update run by hand finds the install on its own.
$v2 = Msi "0.18.2"
$code = Msiexec "/i `"$v2`" /qn /norestart"
Check ($code -in 0, 3010) "the next MSI updates in place ($code)"
Check ((Program $defaultFolder) -eq "wapfast.exe msi-0.18.2-x64") "the program is the new one"
Check ((Entries) -eq 1) "Settings > Apps still lists WapFast once"
Check (Test-Path $desktop) "the desktop shortcut survives the update"

# 4. Uninstalling while WapFast runs is refused, untouched.
$fake = Join-Path $root "running"
New-Item -ItemType Directory $fake | Out-Null
Copy-Item "$env:SystemRoot\System32\PING.EXE" (Join-Path $fake "wapfast.exe")
$running = Start-Process (Join-Path $fake "wapfast.exe") -ArgumentList "-n 600 127.0.0.1" -PassThru -WindowStyle Hidden
try {
  $code = Msiexec "/x `"$v2`" /qn /norestart"
  Check ($code -ne 0 -and $code -ne 3010) "uninstalling while WapFast runs is refused ($code)"
  Check (Select-String -Quiet -Encoding unicode "WapFast is running" $script:lastLog) "by the check for a running WapFast"
  Check ((Program $defaultFolder) -eq "wapfast.exe msi-0.18.2-x64") "nothing was removed"
} finally {
  Stop-Process -Id $running.Id -Force
}

# 5. Uninstalling once it has quit removes everything.
$code = Msiexec "/x `"$v2`" /qn /norestart"
Check ($code -in 0, 3010) "uninstalling removes WapFast ($code)"
Check (-not (Test-Path $defaultFolder)) "the program folder is gone"
Check (-not (Test-Path $startMenu)) "the Start menu shortcut is gone"
Check (-not (Test-Path $desktop)) "the desktop shortcut is gone"
Check ((Entries) -eq 0) "Settings > Apps no longer lists WapFast"

# 6. An Inno install in a folder of its own, taken over by an MSI run by hand.
$custom = Join-Path $env:LOCALAPPDATA "WapFast Elsewhere"
Inno "0.18.0" "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CURRENTUSER `"/DIR=$custom`""
$code = Msiexec "/i `"$v1`" /qn /norestart"
Check ($code -in 0, 3010) "a hand-run MSI takes over the Inno install ($code)"
Check ((Program $custom) -eq "wapfast.exe msi-0.18.1-x64") "it installs into Inno's folder"
Check (-not (Test-Path $defaultFolder)) "and not into the default one"
Check (-not (Test-Path $desktop)) "no desktop shortcut appears that Inno did not make"
$code = Msiexec "/x `"$v1`" /qn /norestart"
Check ($code -in 0, 3010) "and uninstalls ($code)"
Check (-not (Test-Path $custom)) "leaving no folder behind"

# 7. The Fluent installer in a folder of its own, taken over by an MSI run by hand.
$fluentCustom = Join-Path $env:LOCALAPPDATA "WapFast Fluent Elsewhere"
Fluent "0.22.0" "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /CLOSEAPPLICATIONS /NORESTARTAPPLICATIONS `"/DIR=$fluentCustom`""
Check (Test-Path (Join-Path $fluentCustom "Uninstall.exe")) "the Fluent setup installs its uninstaller"
Check (Test-Path (Join-Path $fluentCustom "uninstall-meta.json")) "the Fluent setup writes uninstaller metadata"
Check (Test-Path $innoKey) "the Fluent setup registers the shared Settings > Apps identity"
Check ((Get-ItemProperty $innoKey).'Inno Setup: App Path' -eq $fluentCustom) "the Fluent setup records its install folder for the MSI"
$code = Msiexec "/i `"$v1`" /qn /norestart"
Check ($code -in 0, 3010) "a hand-run MSI takes over the Fluent install ($code)"
Check ((Program $fluentCustom) -eq "wapfast.exe msi-0.18.1-x64") "it installs into the setup program's folder"
Check (-not (Test-Path (Join-Path $fluentCustom "Uninstall.exe"))) "the setup uninstaller is gone"
Check (-not (Test-Path (Join-Path $fluentCustom "uninstall-meta.json"))) "the uninstaller metadata is gone"
Check (-not (Test-Path $innoKey)) "the setup program's Settings > Apps entry is gone"
Check ((Entries) -eq 1) "Settings > Apps lists WapFast once after the takeover"
Check (-not (Test-Path $desktop)) "no desktop shortcut appears that the setup did not make"
$code = Msiexec "/x `"$v1`" /qn /norestart"
Check ($code -in 0, 3010) "and uninstalls ($code)"
Check (-not (Test-Path $fluentCustom)) "leaving no folder behind"

# 8. The Windows on ARM package builds.
Msi "0.18.1" "arm64" | Out-Null
Check $true "the arm64 MSI builds"
