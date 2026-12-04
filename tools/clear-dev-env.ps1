$prefixes = @("ASPNETCORE", "Api", "AzureAd")

$toClear = Get-ChildItem Env: |
	Where-Object {
		$name = $_.Name
		$prefixes | ForEach-Object { if ($name.StartsWith($_, [System.StringComparison]::OrdinalIgnoreCase)) { return $true } }
	} |
	Select-Object -ExpandProperty Name

if (-not $toClear) {
	Write-Host "No matching environment variables to clear in current shell session."
	exit 0
}

foreach ($name in $toClear) {
	Remove-Item ("Env:{0}" -f $name) -ErrorAction SilentlyContinue
}

Write-Host "Cleared from current shell session:"
$toClear | Sort-Object | ForEach-Object { Write-Host ("  {0}" -f $_) }
