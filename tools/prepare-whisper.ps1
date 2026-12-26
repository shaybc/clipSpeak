# Prepares pinned CPU-only assets at build time; installed ClipSpeak never downloads them.
$ErrorActionPreference = 'Stop'
function Get-Sha256([string] $path) {
    $stream = [System.IO.File]::OpenRead($path)
    $hash = [System.Security.Cryptography.SHA256]::Create()
    try { return [BitConverter]::ToString($hash.ComputeHash($stream)).Replace('-', '') }
    finally { $hash.Dispose(); $stream.Dispose() }
}
$root = Split-Path $PSScriptRoot -Parent
$assets = Join-Path $root 'ClipSpeak\Whisper'
$cache = Join-Path $root 'artifacts\whisper-build'
$revision = 'd1be6fde11ac6e0407606b4e42fe72d34add8037'
$modelHash = 'A03779C86DF3323075F5E796CB2CE5029F00EC8869EEE3FDFB897AFE36C6D002'
New-Item -ItemType Directory -Force $assets, $cache | Out-Null
$archive = Join-Path $cache 'source.zip'
if (!(Test-Path -LiteralPath $archive)) {
    Invoke-WebRequest -UseBasicParsing -Uri "https://api.github.com/repos/ggml-org/whisper.cpp/zipball/$revision" -OutFile $archive
}
if ((Get-Sha256 $archive) -ne '211FD125A02C30B38D6C0AA5D6635371679B5725DE709200C09F95CA8A835CEB') {
    throw 'Pinned whisper.cpp source checksum mismatch.'
}
$source = Join-Path $cache 'source\ggml-org-whisper.cpp-d1be6fd'
if (!(Test-Path -LiteralPath (Join-Path $source 'CMakeLists.txt'))) {
    Expand-Archive -LiteralPath $archive -DestinationPath (Join-Path $cache 'source') -Force
}
$model = Join-Path $assets 'ggml-base.en.bin'
if (!(Test-Path -LiteralPath $model)) {
    Invoke-WebRequest -UseBasicParsing -Uri 'https://huggingface.co/ggerganov/whisper.cpp/resolve/5359861c739e955e79d9a303bcbc70fb988958b1/ggml-base.en.bin' -OutFile $model
}
if ((Get-Sha256 $model) -ne $modelHash) {
    throw 'Bundled English model checksum mismatch. Remove the incomplete model and prepare again.'
}
$hebrewModel = Join-Path $assets 'ggml-base.bin'
if (!(Test-Path -LiteralPath $hebrewModel)) {
    Invoke-WebRequest -UseBasicParsing -Uri 'https://huggingface.co/ggerganov/whisper.cpp/resolve/5359861c739e955e79d9a303bcbc70fb988958b1/ggml-base.bin' -OutFile $hebrewModel
}
if ((Get-Sha256 $hebrewModel) -ne '60ED5BC3DD14EEA856493D334349B405782DDCAF0028D4B5DF4088345FBA2EFE') {
    throw 'Bundled multilingual Hebrew model checksum mismatch. Remove the incomplete model and prepare again.'
}
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
if (!(Test-Path -LiteralPath $vswhere)) { throw 'Install Visual Studio C++ Build Tools to prepare Whisper.' }
$visualStudio = & $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$visualStudio) { throw 'The Visual Studio x64 C++ toolchain was not found.' }
$vcvars = Join-Path $visualStudio 'VC\Auxiliary\Build\vcvars64.bat'
$bridge = Join-Path $root 'native\ClipSpeak.Whisper'
foreach ($variant in @('baseline', 'avx2')) {
    $build = Join-Path $cache "native-$variant"
    $avx2 = if ($variant -eq 'avx2') { 'ON' } else { 'OFF' }
    $configure = "cmake -S `"$bridge`" -B `"$build`" -G `"NMake Makefiles`" -DCMAKE_BUILD_TYPE=Release -DCLIPSPEAK_AVX2=$avx2 -DWHISPER_SOURCE_DIR=`"$source`""
    & cmd.exe /d /c "call `"$vcvars`" >nul && $configure && cmake --build `"$build`" --target ClipSpeakWhisper"
    if ($LASTEXITCODE -ne 0) { throw "Whisper $variant CPU bridge build failed." }
    $name = if ($variant -eq 'avx2') { 'ClipSpeak.Whisper.Avx2.dll' } else { 'ClipSpeak.Whisper.dll' }
    Copy-Item -LiteralPath (Join-Path $build $name) -Destination $assets -Force
}
Copy-Item -LiteralPath (Join-Path $source 'LICENSE') -Destination (Join-Path $assets 'whisper.cpp-LICENSE.txt') -Force
Copy-Item -LiteralPath (Join-Path $source 'LICENSE') -Destination (Join-Path $assets 'ggml-LICENSE.txt') -Force
& (Join-Path $PSScriptRoot 'prepare-ivrit-ai.ps1')
Write-Host 'Verified English, multilingual Hebrew, and ivrit.ai Hebrew models and CPU runtimes are ready for offline packaging.'
