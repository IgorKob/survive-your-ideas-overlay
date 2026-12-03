# Сборка релизного архива SYI Overlay.
# Требуется .NET 10 SDK (https://dotnet.microsoft.com).
param(
    [string]$Output = (Join-Path $PSScriptRoot 'dist')
)

$ErrorActionPreference = 'Stop'

$project = Join-Path $PSScriptRoot 'src\SyiOverlay'
$dictionary = Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'data') -Filter '*.txt' | Select-Object -First 1
$zipPath = Join-Path $PSScriptRoot 'SYI Overlay.zip'

Write-Host 'Публикация self-contained сборки...'
dotnet publish $project `
    -c Release `
    -r win-x64 `
    --self-contained true `
    -p:PublishSingleFile=true `
    -p:EnableCompressionInSingleFile=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -p:DebugType=none `
    -o $Output

Copy-Item -LiteralPath $dictionary.FullName -Destination $Output -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'README.md') -Destination (Join-Path $Output 'README.md') -Force

if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath }

# Упаковка с корректными именами (UTF-8) и разделителями '/'
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$stream = [IO.File]::Create($zipPath)
$archive = New-Object System.IO.Compression.ZipArchive($stream, [System.IO.Compression.ZipArchiveMode]::Create, $true)
foreach ($file in Get-ChildItem -LiteralPath $Output -File) {
    $entry = $archive.CreateEntry(('SYI Overlay/' + $file.Name), [System.IO.Compression.CompressionLevel]::Optimal)
    $entry.LastWriteTime = $file.LastWriteTime
    $input = [IO.File]::OpenRead($file.FullName)
    $output = $entry.Open()
    $input.CopyTo($output)
    $output.Dispose()
    $input.Dispose()
}
$archive.Dispose()
$stream.Dispose()

Write-Host "Готово: $zipPath"
