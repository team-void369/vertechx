param(
    [int]$Port = 8787
)

$ErrorActionPreference = 'Stop'
$Root = $PSScriptRoot
$BackendDir = Join-Path $Root 'backend'
$PublicDir = Join-Path $Root 'public'
$DataDir = Join-Path $Root 'data'

$csFiles = @(
    (Join-Path $BackendDir 'Models.cs'),
    (Join-Path $BackendDir 'CryptoEngine.cs'),
    (Join-Path $BackendDir 'PaperEngine.cs'),
    (Join-Path $BackendDir 'ForensicsEngine.cs'),
    (Join-Path $BackendDir 'QuestionSeeder.cs'),
    (Join-Path $BackendDir 'DataStore.cs'),
    (Join-Path $BackendDir 'HttpServer.cs')
)

Write-Host "[GHOST PAPERS] Compiling backend engine..."
Add-Type -Path $csFiles -ReferencedAssemblies @('System.Web.Extensions', 'System.Net', 'System.Core')

Write-Host "[GHOST PAPERS] Initializing datastore (40 setters, 3,000 questions, 500 centers)..."
$store = New-Object GhostPapers.DataStore($DataDir)
$router = New-Object GhostPapers.ApiRouter($store, $PublicDir)
$server = New-Object GhostPapers.TcpHttpServer($router, $Port)

Write-Host "[GHOST PAPERS] Ready in your browser:"
Write-Host "  Localhost : http://localhost:$Port"
Write-Host "  Loopback  : http://127.0.0.1:$Port"
try {
    $lanIps = [System.Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces() |
        Where-Object { $_.OperationalStatus -eq 'Up' -and $_.NetworkInterfaceType -ne 'Loopback' } |
        ForEach-Object { $_.GetIPProperties().UnicastAddresses } |
        Where-Object { $_.Address.AddressFamily -eq 'InterNetwork' } |
        Select-Object -ExpandProperty Address
    foreach ($ip in $lanIps) {
        Write-Host "  Phone/Mac : http://$($ip.ToString()):$Port"
    }
} catch {}
$server.Start()
