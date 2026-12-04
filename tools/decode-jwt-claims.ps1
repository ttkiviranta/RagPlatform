$secure = Read-Host "Paste API access token" -AsSecureString

$token = [System.Net.NetworkCredential]::new("", $secure).Password

$payload = $token.Split('.')[1].Replace('-', '+').Replace('_', '/')

while ($payload.Length % 4) {
	$payload += '='
}

$claims = [Text.Encoding]::UTF8.GetString(
	[Convert]::FromBase64String($payload)
) | ConvertFrom-Json

$claims | Select-Object aud, iss, ver, scp, tid, oid
