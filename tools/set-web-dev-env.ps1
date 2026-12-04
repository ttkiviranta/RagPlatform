$env:ASPNETCORE_ENVIRONMENT = "Development"
$env:Api__AllowInsecureRemoteHttp = "true"

Write-Host "Set for current shell session:"
Write-Host "  ASPNETCORE_ENVIRONMENT=$($env:ASPNETCORE_ENVIRONMENT)"
Write-Host "  Api__AllowInsecureRemoteHttp=$($env:Api__AllowInsecureRemoteHttp)"
Write-Host ""
Write-Host "No machine-specific IP addresses were set."
