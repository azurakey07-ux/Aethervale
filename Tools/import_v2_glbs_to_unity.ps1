param(
    [string]$ZipPath = "$env:USERPROFILE\Downloads\AethervaleV2_All_17_GLBs.zip"
)

$ErrorActionPreference = "Stop"
$proj = "c:\Users\Ibnu\Videos\coba coba\My project"
$dest = Join-Path $proj "Assets\Art\AethervaleV2"

if (-not (Test-Path $ZipPath)) {
    Write-Error "File ZIP belum ditemukan di: $ZipPath`nPastikan AethervaleV2_All_17_GLBs.zip sudah selesai diunduh dari Colab."
    exit 1
}

Write-Host "[1/3] Mengekstrak $ZipPath -> $dest ..."
Expand-Archive -Path $ZipPath -DestinationPath $dest -Force

$glbs = Get-ChildItem $dest -Recurse -Filter "*.glb"
Write-Host "[2/3] Total .glb terpasang di Assets/Art/AethervaleV2/: $($glbs.Count)"
$glbs | ForEach-Object {
    $rel = $_.FullName.Replace("$dest\", "")
    Write-Host ("  - {0,-42} {1:N2} MB" -f $rel, ($_.Length / 1MB))
}

$unityProc = Get-Process Unity -ErrorAction SilentlyContinue
if ($unityProc) {
    Write-Host "[3/3] Unity Editor sedang terbuka. Fokus ke jendela Unity agar auto-import selesai, lalu klik: Aethervale -> Build Aethervale 2.0 (Full BG3 Edition)."
} else {
    $unityExe = "C:\Program Files\Unity\Hub\Editor\6000.6.10f1\Editor\Unity.exe"
    if (Test-Path $unityExe) {
        Write-Host "[3/3] Menjalankan Unity batchmode untuk auto-import 17 GLB & rebuild Aethervale_v2.unity..."
        & $unityExe -batchmode -quit -projectPath $proj -executeMethod Aethervale.EditorTools.AethervaleV2Builder.BuildAethervaleV2Scene -logFile (Join-Path $proj "Logs\v2_batch_import.log")
        Write-Host "SELESAI! Cek log: $proj\Logs\v2_batch_import.log"
    } else {
        Write-Host "[3/3] Buka Unity lalu klik: Aethervale -> Build Aethervale 2.0 (Full BG3 Edition)."
    }
}
