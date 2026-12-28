[CmdletBinding()]
param(
    [string]$Organization,
    [string]$Benefit,
    [string]$SupportEmail,
    [uri]$UpdateFeed,
    [string]$PublicKey,
    [string]$CertThumbprint,
    [string]$PfxPath,
    [string]$PfxPassword,
    [switch]$Installer,
    [switch]$Stage,
    [switch]$Test,
    [switch]$Package
)
$ErrorActionPreference = 'Stop'
Set-Location (Split-Path $PSScriptRoot)
$framework = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$edition = 'Preview'
$output = 'dist\Sticky'
if ($Organization -or $Benefit) {
    $Organization = ([guid]$Organization).ToString()
    $Benefit = ([guid]$Benefit).ToString()
    $edition = 'Paid'
    $output = 'dist\Sticky-Paid'
}
if ($Stage) { $output = "artifacts\stage\$edition" }
foreach ($directory in @($output, 'artifacts\obj', 'artifacts\tests')) {
    New-Item -ItemType Directory -Force $directory | Out-Null
}
$feed = ''
$key = ''
if ($UpdateFeed -or $PublicKey) {
    if (!$UpdateFeed -or $UpdateFeed.Scheme -ne 'https' -or !$PublicKey) {
        throw 'Provide HTTPS feed and RSA public XML file together'
    }
    $rsa = [Security.Cryptography.RSA]::Create()
    $xml = Get-Content $PublicKey -Raw
    if ($xml -match '<D>') { throw 'Use a public key only' }
    $rsa.FromXmlString($xml)
    if ($rsa.KeySize -lt 2048) { throw 'Use at least 2048 bits' }
    $key = $rsa.ToXmlString($false)
    $feed = $UpdateFeed.AbsoluteUri
}
if ($SupportEmail -and $SupportEmail -notmatch '^[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}$') {
    throw 'Invalid support email'
}
"class Config { public const string Support = ""$SupportEmail"", Org = ""$Organization"", Benefit = ""$Benefit"", Feed = ""$feed"", PublicKey = ""$key""; }" |
    Set-Content artifacts\obj\Config.g.cs -Encoding UTF8
$sources = @(Get-ChildItem src -Recurse -Filter *.cs | Select-Object -ExpandProperty FullName)
$sources += 'artifacts\obj\Config.g.cs'
$references = 'WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Web.Extensions.dll,System.Security.dll'
function Build-Executable($destination, $defines, $files) {
    $iconResources = @(
        '/resource:src/UI/Controls.xaml,Controls.xaml',
        '/resource:src/UI/Library.xaml,Library.xaml',
        '/resource:assets/icons/agent-claude.png,agent-claude.png',
        '/resource:assets/icons/agent-codex.png,agent-codex.png',
        '/resource:assets/icons/agent-antigravity.png,agent-antigravity.png',
        '/resource:assets/icons/agent-grok.png,agent-grok.png',
        '/resource:assets/icons/agent-devin.png,agent-devin.png',
        '/resource:assets/fonts/PatrickHand-Regular.ttf,PatrickHand-Regular.ttf',
        '/resource:assets/fonts/OFL.txt,OFL.txt',
        '/resource:docs/User-Guide.md,User-Guide.md'
    )
    & "$framework\csc.exe" /nologo /codepage:65001 /target:winexe /optimize+ $iconResources "/out:$destination" /win32icon:assets/icons/cat.ico "/define:$defines" "/lib:$framework\WPF" "/r:$references" $files
    if ($LASTEXITCODE) { throw 'Compilation failed' }
}
function Invoke-Sign($targetPath) {
    if (!$CertThumbprint -and !$PfxPath) { return }
    $signtool = Get-Command signtool.exe -ErrorAction SilentlyContinue
    if (!$signtool) { throw 'signtool.exe not found. Install Windows SDK to sign binaries.' }
    $argsList = @('sign', '/fd', 'SHA256', '/tr', 'http://timestamp.digicert.com', '/td', 'SHA256')
    if ($CertThumbprint) { $argsList += @('/sha1', $CertThumbprint) }
    else {
        $argsList += @('/f', $PfxPath)
        if ($PfxPassword) { $argsList += @('/p', $PfxPassword) }
    }
    $argsList += $targetPath
    & $signtool.Source @argsList
    if ($LASTEXITCODE) { throw "Signing failed for $targetPath" }
}
if ($Test) {
    foreach ($mode in 'PREVIEW','PAID') {
        $path = "artifacts\tests\$mode"
        if (Test-Path "$path\assets") { Remove-Item "$path\assets" -Recurse -Force }
        New-Item -ItemType Directory -Force $path | Out-Null
        Build-Executable "$path\Tests.exe" "$mode;TEST" ($sources + 'tests\Test.cs')
        $marker = if ($mode -eq 'PREVIEW') { 'test-result.txt' } else { 'paid-test.txt' }
        $started = [DateTime]::UtcNow
        $run = Start-Process "$path\Tests.exe" -ArgumentList '--test' -WorkingDirectory (Resolve-Path $path) -WindowStyle Hidden -PassThru
        if (!$run.WaitForExit(90000)) {
            $run.Kill()
            throw "$mode tests timed out"
        }
        $result = Get-Item "$path\$marker" -ErrorAction SilentlyContinue
        if ($run.ExitCode -or !$result -or $result.LastWriteTimeUtc -lt $started) {
            $errorFile = Get-Item "$path\test-error.txt" -ErrorAction SilentlyContinue
            if ($errorFile -and $errorFile.LastWriteTimeUtc -ge $started) { throw (Get-Content $errorFile -Raw) }
            throw "$mode tests did not complete (exit code $($run.ExitCode))"
        }
        Write-Output "$mode tests passed"
    }
    Copy-Item artifacts\tests\PREVIEW\*.png docs\screenshots -Force
}
Build-Executable "$output\Sticky.exe" $edition.ToUpperInvariant() $sources
Invoke-Sign "$output\Sticky.exe"
if ($Package) {
    New-Item -ItemType Directory -Force dist | Out-Null
    Compress-Archive -Path "$output\Sticky.exe" -DestinationPath "dist\Sticky-$edition.zip" -Force
}
if ($Installer) {
    $iscc = Get-Command iscc.exe -ErrorAction SilentlyContinue
    $isccPath = if ($iscc) { $iscc.Source } elseif (Test-Path "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe") { "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" } elseif (Test-Path "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") { "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" } else { $null }
    if (!$isccPath) { throw 'Inno Setup 6 (ISCC.exe) not found. Install Inno Setup 6 to compile scripts\Sticky.iss.' }
    $ver = (Get-Item "$output\Sticky.exe").VersionInfo.FileVersion
    $shortVer = ($ver.Split('.')[0..2] -join '.')
    $absOut = (Resolve-Path $output).Path
    & $isccPath "/DEdition=$edition" "/DAppVersion=$shortVer" "/DSourceDir=$absOut" 'scripts\Sticky.iss'
    if ($LASTEXITCODE) { throw 'Installer compilation failed' }
    Invoke-Sign "dist\Sticky-$edition-$shortVer-Setup.exe"
}
