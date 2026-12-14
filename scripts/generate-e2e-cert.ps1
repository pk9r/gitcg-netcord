param(
    [string]$OutputPath = "deploy/e2e/certs/localhost.pem",
    [int]$ValidDays = 365
)

$ErrorActionPreference = "Stop"

$repoRoot = Split-Path -Parent $PSScriptRoot
$resolvedOutput = if ([System.IO.Path]::IsPathRooted($OutputPath)) {
    $OutputPath
} else {
    Join-Path $repoRoot $OutputPath
}

$certDir = Split-Path -Parent $resolvedOutput
if (-not (Test-Path $certDir)) {
    New-Item -ItemType Directory -Path $certDir -Force | Out-Null
}

$openssl = Get-Command openssl -ErrorAction SilentlyContinue
if ($null -ne $openssl) {
    $tmpKey = [System.IO.Path]::GetTempFileName()
    $tmpCrt = [System.IO.Path]::GetTempFileName()
    try {
        & $openssl.Source req -x509 -newkey rsa:2048 -nodes `
            -keyout $tmpKey `
            -out $tmpCrt `
            -days $ValidDays `
            -subj "/CN=localhost" `
            -addext "subjectAltName=DNS:localhost,IP:127.0.0.1"
        if ($LASTEXITCODE -ne 0) {
            throw "openssl exited with code $LASTEXITCODE"
        }

        $combined = (Get-Content -Raw $tmpCrt) + (Get-Content -Raw $tmpKey)
        [System.IO.File]::WriteAllText($resolvedOutput, $combined, [System.Text.UTF8Encoding]::new($false))
    }
    finally {
        Remove-Item -Path $tmpKey, $tmpCrt -ErrorAction SilentlyContinue
    }
}
else {
    Add-Type -AssemblyName System.Security
    $rsa = [System.Security.Cryptography.RSA]::Create(2048)
    try {
        $req = [System.Security.Cryptography.X509Certificates.CertificateRequest]::new(
            "CN=localhost",
            $rsa,
            [System.Security.Cryptography.HashAlgorithmName]::SHA256,
            [System.Security.Cryptography.RSASignaturePadding]::Pkcs1
        )

        $sanBuilder = [System.Security.Cryptography.X509Certificates.SubjectAlternativeNameBuilder]::new()
        $sanBuilder.AddDnsName("localhost")
        $sanBuilder.AddIpAddress([System.Net.IPAddress]::Loopback)
        $req.CertificateExtensions.Add($sanBuilder.Build())

        $notBefore = [DateTimeOffset]::UtcNow.AddMinutes(-5)
        $notAfter = $notBefore.AddDays($ValidDays)
        $cert = $req.CreateSelfSigned($notBefore, $notAfter)

        $certPem = $cert.ExportCertificatePem()
        $keyPem = $rsa.ExportPkcs8PrivateKeyPem()
        $combined = "$certPem`n$keyPem`n"
        [System.IO.File]::WriteAllText($resolvedOutput, $combined, [System.Text.UTF8Encoding]::new($false))
    }
    finally {
        $rsa.Dispose()
    }
}

Write-Host "Generated self-signed HAProxy TLS certificate at: $resolvedOutput"
