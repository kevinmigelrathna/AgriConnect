# Optional local development override. Creates random keys as user environment
# variables so no secrets are stored in the repository.
#
# This is not required for a normal Visual Studio run: the services generate a
# shared per-user key store automatically in Development. Use this script when
# you want environment variables to supply the keys instead (for example on a
# build agent, or when the local key store cannot be created).
#
# Run:  powershell -ExecutionPolicy Bypass -File setup-dev.ps1

function New-Key {
    $bytes = New-Object byte[] 32
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $rng.GetBytes($bytes)
    $rng.Dispose()
    [Convert]::ToBase64String($bytes)
}

$names = @(
    'Jwt__Key',
    'ServiceAuthentication__FarmerToOfficerKey',
    'ServiceAuthentication__OfficerToFarmerKey',
    'ServiceAuthentication__FarmerToSupplierKey'
)

foreach ($name in $names) {
    if ([Environment]::GetEnvironmentVariable($name, 'User')) {
        Write-Host "$name already set, keeping it."
    } else {
        [Environment]::SetEnvironmentVariable($name, (New-Key), 'User')
        Write-Host "$name created."
    }
}

# Lets the services trust each other's HTTPS certificate
dotnet dev-certs https --trust

Write-Host "Done. Close and reopen Visual Studio and any terminals before starting the services."
