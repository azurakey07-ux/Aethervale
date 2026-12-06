param(
    [string]$ZipPath = "",
    [string]$ProjectRoot = "c:\Users\Ibnu\Videos\coba coba\My project"
)

$ErrorActionPreference = "Stop"

if ([string]::IsNullOrWhiteSpace($ZipPath)) {
    $downloads = Join-Path $env:USERPROFILE "Downloads"
    $candidate = Join-Path $downloads "AethervaleV2_Wave2_All_16_GLBs.zip"
    if (Test-Path $candidate) {
        $ZipPath = $candidate
    } else {
        $latest = Get-ChildItem -Path $downloads -Filter "*Wave2*.zip" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
        if ($null -ne $latest) {
            $ZipPath = $latest.FullName
        }
    }
}

if ([string]::IsNullOrWhiteSpace($ZipPath) -or -not (Test-Path $ZipPath)) {
    Write-Host "[ERROR] ZIP Wave 2 tidak ditemukan di Downloads. Sertakan -ZipPath <path>." -ForegroundColor Red
    exit 1
}

$targetDir = Join-Path $ProjectRoot "Assets\Art\AethervaleV2"
if (-not (Test-Path $targetDir)) {
    New-Item -ItemType Directory -Path $targetDir -Force | Out-Null
}

Write-Host "[Import] Mengekstrak $ZipPath -> $targetDir ..." -ForegroundColor Cyan
Expand-Archive -Path $ZipPath -DestinationPath $targetDir -Force

$wave2Folder = Join-Path $targetDir "Wave2_Buildings"
if (Test-Path $wave2Folder) {
    $glbs = Get-ChildItem -Path $wave2Folder -Filter "*.glb"
    Write-Host "[OK] Ditemukan $($glbs.Count) GLB di $wave2Folder" -ForegroundColor Green
    $glbs | Select-Object Name, @{Name='KB';Expression={[math]::Round($_.Length/1KB,1)}} | Format-Table -AutoSize
} else {
    Write-Host "[WARN] Subfolder Wave2_Buildings tidak ditemukan setelah ekstrak, cek isi $targetDir." -ForegroundColor Yellow
}
