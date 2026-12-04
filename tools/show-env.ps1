$prefixes = @("ASPNETCORE", "Api", "AzureAd")

$variables = Get-ChildItem Env: |
	Where-Object {
		$name = $_.Name
		$prefixes | ForEach-Object { if ($name.StartsWith($_, [System.StringComparison]::OrdinalIgnoreCase)) { return $true } }
	} |
	Sort-Object Name

if (-not $variables) {
	Write-Host "No matching environment variables found for prefixes: ASPNETCORE, Api, AzureAd."
	exit 0
}

$variables | ForEach-Object {
	Write-Host ("{0}={1}" -f $_.Name, $_.Value)
}
