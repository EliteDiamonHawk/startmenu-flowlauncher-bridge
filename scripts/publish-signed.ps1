[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [string]$Runtime = 'win-x64',
    [string]$OutputPath = '',
    [string]$SignToolPath = ''
)

$ErrorActionPreference = 'Stop'

function Test-IsAdministrator {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = [Security.Principal.WindowsPrincipal]::new($identity)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function ConvertTo-ProcessArgument {
    param([Parameter(Mandatory)][string]$Value)

    if ($Value -notmatch '[\s"]') {
        return $Value
    }

    return '"' + $Value.Replace('"', '\"') + '"'
}

function Invoke-ElevatedScript {
    $hostPath = (Get-Process -Id $PID).Path
    if ([string]::IsNullOrWhiteSpace($hostPath)) {
        throw 'Could not determine the current PowerShell executable for elevation.'
    }

    $arguments = [System.Collections.Generic.List[string]]::new()
    $arguments.Add('-NoProfile')
    $arguments.Add('-ExecutionPolicy')
    $arguments.Add('Bypass')
    $arguments.Add('-File')
    $arguments.Add((ConvertTo-ProcessArgument -Value $PSCommandPath))
    $arguments.Add('-Configuration')
    $arguments.Add((ConvertTo-ProcessArgument -Value $Configuration))
    $arguments.Add('-Runtime')
    $arguments.Add((ConvertTo-ProcessArgument -Value $Runtime))

    if (-not [string]::IsNullOrWhiteSpace($OutputPath)) {
        $arguments.Add('-OutputPath')
        $arguments.Add((ConvertTo-ProcessArgument -Value $OutputPath))
    }

    if (-not [string]::IsNullOrWhiteSpace($SignToolPath)) {
        $arguments.Add('-SignToolPath')
        $arguments.Add((ConvertTo-ProcessArgument -Value $SignToolPath))
    }

    try {
        $elevated = Start-Process `
            -FilePath $hostPath `
            -Verb RunAs `
            -ArgumentList ($arguments -join ' ') `
            -Wait `
            -PassThru
    }
    catch {
        throw "Administrator elevation was cancelled or failed: $($_.Exception.Message)"
    }

    exit $elevated.ExitCode
}

function Resolve-SignTool {
    param([string]$RequestedPath)

    if (-not [string]::IsNullOrWhiteSpace($RequestedPath)) {
        $resolved = (Resolve-Path -LiteralPath $RequestedPath -ErrorAction Stop).Path
        if ([IO.Path]::GetFileName($resolved) -ine 'signtool.exe') {
            throw "The supplied signing tool is not signtool.exe: $resolved"
        }

        return $resolved
    }

    $sdkRoot = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
    if (-not (Test-Path -LiteralPath $sdkRoot)) {
        throw "Windows SDK was not found at $sdkRoot. Install the Windows SDK or pass -SignToolPath."
    }

    $candidate = Get-ChildItem -LiteralPath $sdkRoot -Filter 'signtool.exe' -File -Recurse -ErrorAction SilentlyContinue |
        Where-Object { $_.DirectoryName -match '\\x64$' } |
        Sort-Object FullName -Descending |
        Select-Object -First 1

    if ($null -eq $candidate) {
        throw "Microsoft Windows SDK signtool.exe was not found below $sdkRoot."
    }

    return $candidate.FullName
}

function Resolve-ManifestTool {
    $sdkRoot = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
    $candidate = Get-ChildItem -LiteralPath $sdkRoot -Filter 'mt.exe' -File -Recurse -ErrorAction SilentlyContinue |
        Where-Object { $_.DirectoryName -match '\\x64$' } |
        Sort-Object FullName -Descending |
        Select-Object -First 1

    if ($null -eq $candidate) {
        throw "Microsoft Windows SDK mt.exe was not found below $sdkRoot."
    }

    return $candidate.FullName
}

function Test-CodeSigningCertificate {
    param([Parameter(Mandatory)][System.Security.Cryptography.X509Certificates.X509Certificate2]$Certificate)

    if (-not $Certificate.HasPrivateKey -or $Certificate.NotAfter -le (Get-Date)) {
        return $false
    }

    return @($Certificate.EnhancedKeyUsageList | ForEach-Object { $_.ObjectId.Value }) -contains '1.3.6.1.5.5.7.3.3'
}

function Get-OrCreateSigningCertificate {
    $subject = 'CN=StartFlowBridge Development Code Signing'
    $certificate = Get-ChildItem Cert:\LocalMachine\My |
        Where-Object { $_.Subject -eq $subject -and (Test-CodeSigningCertificate -Certificate $_) } |
        Sort-Object NotAfter -Descending |
        Select-Object -First 1

    if ($null -eq $certificate) {
        Write-Host 'Creating a machine-local development Code Signing certificate.'
        $certificate = New-SelfSignedCertificate `
            -Subject $subject `
            -Type CodeSigningCert `
            -KeyAlgorithm RSA `
            -KeyLength 3072 `
            -HashAlgorithm SHA256 `
            -KeyExportPolicy NonExportable `
            -NotAfter (Get-Date).AddYears(3) `
            -CertStoreLocation Cert:\LocalMachine\My
    }
    else {
        Write-Host "Reusing signing certificate $($certificate.Thumbprint)."
    }

    $trusted = Get-ChildItem Cert:\LocalMachine\Root |
        Where-Object { $_.Thumbprint -eq $certificate.Thumbprint } |
        Select-Object -First 1

    if ($null -eq $trusted) {
        $certificateFile = Join-Path ([IO.Path]::GetTempPath()) "StartFlowBridge-$($certificate.Thumbprint).cer"
        try {
            Export-Certificate -Cert $certificate -FilePath $certificateFile -Type CERT | Out-Null
            Import-Certificate -FilePath $certificateFile -CertStoreLocation Cert:\LocalMachine\Root | Out-Null
            Write-Host 'Trusted the development certificate in the Local Machine Root store.'
        }
        finally {
            if (Test-Path -LiteralPath $certificateFile) {
                Remove-Item -LiteralPath $certificateFile -Force
            }
        }
    }

    return $certificate
}

function New-UiAccessManifest {
    param([Parameter(Mandatory)][string]$Path)

    @'
<?xml version="1.0" encoding="utf-8"?>
<assembly xmlns="urn:schemas-microsoft-com:asm.v1" manifestVersion="1.0">
  <assemblyIdentity version="1.0.0.0" name="StartFlowBridge.app" />
  <trustInfo xmlns="urn:schemas-microsoft-com:asm.v3">
    <security>
      <requestedPrivileges>
        <requestedExecutionLevel level="asInvoker" uiAccess="true" />
      </requestedPrivileges>
    </security>
  </trustInfo>
</assembly>
'@ | Set-Content -LiteralPath $Path -Encoding UTF8
}

function Assert-EmbeddedUiAccessManifest {
    param(
        [Parameter(Mandatory)][string]$ManifestTool,
        [Parameter(Mandatory)][string]$ExecutablePath,
        [Parameter(Mandatory)][string]$ExtractionPath
    )

    & $ManifestTool "-inputresource:$ExecutablePath;#1" "-out:$ExtractionPath"
    if ($LASTEXITCODE -ne 0) {
        throw "mt.exe could not extract the manifest from $ExecutablePath."
    }

    [xml]$manifest = Get-Content -LiteralPath $ExtractionPath -Raw
    $namespaceManager = [System.Xml.XmlNamespaceManager]::new($manifest.NameTable)
    $namespaceManager.AddNamespace('asmv3', 'urn:schemas-microsoft-com:asm.v3')
    $executionLevel = $manifest.SelectSingleNode('//asmv3:requestedExecutionLevel', $namespaceManager)

    if ($null -eq $executionLevel -or
        $executionLevel.GetAttribute('level') -ne 'asInvoker' -or
        $executionLevel.GetAttribute('uiAccess') -ne 'true') {
        throw 'The published executable does not contain the expected asInvoker/uiAccess manifest.'
    }
}

if (-not (Test-IsAdministrator)) {
    Invoke-ElevatedScript
}

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repositoryRoot 'src\StartFlowBridge\StartFlowBridge.csproj'
$resolvedOutputPath = if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    Join-Path $repositoryRoot "artifacts\publish-signed\$Runtime"
}
elseif ([IO.Path]::IsPathRooted($OutputPath)) {
    $OutputPath
}
else {
    Join-Path $repositoryRoot $OutputPath
}

$resolvedOutputPath = [IO.Path]::GetFullPath($resolvedOutputPath)
$temporaryRoot = Join-Path ([IO.Path]::GetTempPath()) "StartFlowBridge-publish-$([Guid]::NewGuid().ToString('N'))"
$temporaryManifest = Join-Path $temporaryRoot 'uiAccess.manifest'
$extractedManifest = Join-Path $temporaryRoot 'embedded.manifest'

try {
    if (-not (Test-Path -LiteralPath $project)) {
        throw "Project file was not found: $project"
    }

    $signTool = Resolve-SignTool -RequestedPath $SignToolPath
    $manifestTool = Resolve-ManifestTool
    $certificate = Get-OrCreateSigningCertificate

    New-Item -ItemType Directory -Force -Path $resolvedOutputPath | Out-Null
    New-Item -ItemType Directory -Force -Path $temporaryRoot | Out-Null
    New-UiAccessManifest -Path $temporaryManifest

    Write-Host "Restoring $project for $Runtime."
    & dotnet restore $project --runtime $Runtime --ignore-failed-sources
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet restore failed with exit code $LASTEXITCODE."
    }

    Write-Host "Publishing signed candidate to $resolvedOutputPath."
    $publishArguments = @(
        'publish',
        $project,
        '--configuration', $Configuration,
        '--runtime', $Runtime,
        '--no-restore',
        '--self-contained', 'true',
        '--output', $resolvedOutputPath,
        "-p:ApplicationManifest=$temporaryManifest",
        '-p:PublishSingleFile=true',
        '-p:IncludeNativeLibrariesForSelfExtract=true',
        '-p:UseSharedCompilation=false'
    )

    & dotnet @publishArguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed with exit code $LASTEXITCODE."
    }

    $executable = Join-Path $resolvedOutputPath 'StartFlowBridge.exe'
    if (-not (Test-Path -LiteralPath $executable)) {
        throw "Published executable was not found: $executable"
    }

    Write-Host "Signing $executable."
    & $signTool sign /fd SHA256 /sm /sha1 $certificate.Thumbprint $executable
    if ($LASTEXITCODE -ne 0) {
        throw "signtool sign failed with exit code $LASTEXITCODE."
    }

    Write-Host 'Verifying Authenticode signature.'
    & $signTool verify /pa /all $executable
    if ($LASTEXITCODE -ne 0) {
        throw "signtool verify failed with exit code $LASTEXITCODE."
    }

    $authenticode = Get-AuthenticodeSignature -FilePath $executable
    if ($authenticode.Status -ne 'Valid') {
        throw "Authenticode verification returned status '$($authenticode.Status)': $($authenticode.StatusMessage)"
    }

    Write-Host 'Verifying embedded uiAccess manifest.'
    Assert-EmbeddedUiAccessManifest `
        -ManifestTool $manifestTool `
        -ExecutablePath $executable `
        -ExtractionPath $extractedManifest

    Write-Host ''
    Write-Host 'Signed publish completed successfully.' -ForegroundColor Green
    Write-Host "Executable: $executable"
    Write-Host "Certificate: $($certificate.Subject) [$($certificate.Thumbprint)]"
    Write-Host 'The output was not moved. Run it from a secure installation location for Windows to honor uiAccess.' -ForegroundColor Yellow
}
finally {
    if (Test-Path -LiteralPath $temporaryRoot) {
        Remove-Item -LiteralPath $temporaryRoot -Recurse -Force
    }
}
