# 创建（或复用）Windows 版 EnCopy 的本机固定自签名代码签名证书。
# 证书在当前用户证书存储中，有效期 10 年；应用内更新只认同一公钥指纹，换证书后旧版本会拒绝更新。
param()

$ErrorActionPreference = 'Stop'
$subject = 'CN=EnCopy Local Update Signing'
$store = 'Cert:\CurrentUser\My'
$cert = Get-ChildItem $store | Where-Object { $_.Subject -eq $subject -and $_.NotAfter -gt (Get-Date).AddYears(1) } | Sort-Object NotAfter -Descending | Select-Object -First 1
if ($null -eq $cert) {
    $cert = New-SelfSignedCertificate `
        -Subject $subject `
        -CertStoreLocation $store `
        -Type CodeSigningCert `
        -KeyAlgorithm RSA `
        -KeyLength 3072 `
        -HashAlgorithm SHA256 `
        -KeyExportPolicy Exportable `
        -NotAfter (Get-Date).AddYears(10)
    Write-Output "Created signing certificate $($cert.Thumbprint)"
} else {
    Write-Output "Reusing signing certificate $($cert.Thumbprint)"
}

# 不把证书强行写入受信任根存储：更新校验不依赖信任链，只比较公钥指纹与 WinVerifyTrust 摘要验证结果。

$dir = Join-Path $env:LOCALAPPDATA 'EnCopySigning'
New-Item -ItemType Directory -Force -Path $dir | Out-Null
$cerPath = Join-Path $dir 'EnCopyUpdateSigning.cer'
[IO.File]::WriteAllBytes($cerPath, $cert.Export([Security.Cryptography.X509Certificates.X509ContentType]::Cert))
[pscustomobject]@{
    Thumbprint = $cert.Thumbprint
    Subject = $cert.Subject
    NotAfter = $cert.NotAfter.ToString('o')
    Certificate = $cerPath
} | ConvertTo-Json | Set-Content -Path (Join-Path $dir 'certificate.json') -Encoding UTF8
Write-Output "Signing identity ready: $($cert.Thumbprint)"
