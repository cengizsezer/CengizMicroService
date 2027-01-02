# Bordro parametre ekranının şifre özetini üretir. Yazılan şifre ekranda görünmez, hiçbir yere kaydedilmez.
# Çıkan satır Jenkins'e "Secret text" olarak girilir; şifrenin kendisi girilmez.
#
#   powershell -ExecutionPolicy Bypass -File araclar\bordro-sifre-ozeti.ps1
#
# Biçim ve tekrar sayısı CatalogService BordroSifreOzeti.cs ile aynı olmalı (testi var).
param([int]$Tekrar = 600000)
$ErrorActionPreference = 'Stop'

function ConvertTo-Bayt([Security.SecureString]$Gizli) {
    $p = [Runtime.InteropServices.Marshal]::SecureStringToGlobalAllocUnicode($Gizli)
    try {
        $harf = New-Object char[] $Gizli.Length
        [Runtime.InteropServices.Marshal]::Copy($p, $harf, 0, $harf.Length)
        $bayt = [Text.Encoding]::UTF8.GetBytes($harf)
        [Array]::Clear($harf, 0, $harf.Length)
        return , $bayt
    }
    finally { [Runtime.InteropServices.Marshal]::ZeroFreeGlobalAllocUnicode($p) }
}

$bir = Read-Host 'Şifre (en az 10 karakter, yazdığınız görünmez)' -AsSecureString
if ($bir.Length -lt 10) { Write-Host 'Şifre en az 10 karakter olmalı.' -ForegroundColor Red; exit 1 }
$iki = Read-Host 'Aynı şifre, yeniden' -AsSecureString

$a = ConvertTo-Bayt $bir
$b = ConvertTo-Bayt $iki
try {
    if ([Convert]::ToBase64String($a) -cne [Convert]::ToBase64String($b)) {
        Write-Host 'İki yazım aynı değil; özet üretilmedi.' -ForegroundColor Red; exit 1
    }
    $tuz = New-Object byte[] 16
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    $rng.GetBytes($tuz); $rng.Dispose()
    $k = New-Object Security.Cryptography.Rfc2898DeriveBytes($a, $tuz, $Tekrar, [Security.Cryptography.HashAlgorithmName]::SHA256)
    $ozet = $k.GetBytes(32); $k.Dispose()
    $hex = { param($x) [BitConverter]::ToString($x).Replace('-', '').ToLowerInvariant() }
    Write-Host ''
    Write-Host "Jenkins'e girilecek satır:"
    Write-Output "v1-$Tekrar-$(& $hex $tuz)-$(& $hex $ozet)"
}
finally { [Array]::Clear($a, 0, $a.Length); [Array]::Clear($b, 0, $b.Length) }
