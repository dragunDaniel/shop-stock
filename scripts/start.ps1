# Starts SQL Server and the website. Ctrl+C stops the website.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$envFile = Join-Path $root '.env'

function New-Password {
    $bytes = New-Object byte[] 12
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    # The prefix covers the character types that SQL Server and the website require in a password.
    'Aa1_' + -join ($bytes | ForEach-Object { $_.ToString('x2') })
}

if (-not (Test-Path $envFile)) {
    @("MSSQL_SA_PASSWORD=$(New-Password)", "SHOP_PASSWORD=$(New-Password)") | Set-Content $envFile -Encoding ascii
}
$settings = Get-Content $envFile -Raw | ConvertFrom-StringData

docker compose --project-directory $root up --detach --wait
if ($LASTEXITCODE -ne 0) { throw 'Starting SQL Server failed.' }

$env:ConnectionStrings__Shop = "Server=127.0.0.1,14334;Database=ShopStock;User Id=sa;Password=$($settings.MSSQL_SA_PASSWORD);TrustServerCertificate=True"
$env:ShopPassword = $settings.SHOP_PASSWORD
$env:ASPNETCORE_ENVIRONMENT = 'Development'
try {
    Write-Host 'Website: http://localhost:5400. Its password is SHOP_PASSWORD, in the .env file.'
    dotnet run --project (Join-Path $root 'src/ShopStock') --no-launch-profile --urls http://localhost:5400
}
finally {
    Remove-Item Env:ConnectionStrings__Shop, Env:ShopPassword, Env:ASPNETCORE_ENVIRONMENT
}
