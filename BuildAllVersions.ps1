param(
    [string]$BSInstancesRoot = "D:\BSManager\BSInstances",
    [string]$OutDir = ".\dist"
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$csproj = Join-Path $PSScriptRoot "MultiplayerPlusVoiceChat.csproj"
$lic = Join-Path $PSScriptRoot "LICENSE"

if (-not (Test-Path $OutDir)) { New-Item -ItemType Directory -Path $OutDir -Force | Out-Null }

$instances = Get-ChildItem $BSInstancesRoot -Directory | Where-Object {
    (Test-Path (Join-Path $_.FullName "Plugins\SiraUtil.dll")) -and
    (Test-Path (Join-Path $_.FullName "Plugins\BSML.dll"))
}

foreach ($inst in $instances) {
    $verName = if ($inst.Name -eq "Beat Saber") { "1.47.0" } else { $inst.Name }
    Write-Host "Building MultiplayerPlus-VoiceChat for Beat Saber $verName..." -ForegroundColor Cyan

    dotnet build $csproj -c Release -p:BeatSaberDir="$($inst.FullName)" --nologo -v q
    if ($LASTEXITCODE -ne 0) {
        throw "Build failed for $verName"
    }

    $dll = Join-Path $PSScriptRoot "bin\Release\netstandard2.1\MultiplayerPlusVoiceChat.dll"
    $zipPath = Join-Path $OutDir "MultiplayerPlus-VoiceChat-BS$verName.zip"
    if (Test-Path $zipPath) { Remove-Item $zipPath -Force }
    $zip = [System.IO.Compression.ZipFile]::Open($zipPath, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $zip, $dll, "Plugins/MultiplayerPlusVoiceChat.dll", [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $zip, $lic, "LICENSE", [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    }
    finally {
        $zip.Dispose()
    }
    Write-Host "Created $zipPath" -ForegroundColor Green
}

$sumsPath = Join-Path $OutDir "SHA256SUMS.txt"
$lines = Get-ChildItem $OutDir -Filter "MultiplayerPlus-VoiceChat-BS*.zip" | Sort-Object Name | ForEach-Object {
    $h = (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    "$h  $($_.Name)"
}
Set-Content -Path $sumsPath -Value $lines -Encoding ASCII
Write-Host "Created $sumsPath" -ForegroundColor Cyan
