#requires -Version 7.0
param([Parameter(Mandatory)][string]$Output)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/../Installer/Privacy.ps1"
$dir = (New-Item -ItemType Directory -Path $Output).FullName
function Assert-Rejection([string]$File, [string]$Reason) {
    try { Assert-LunarPrivacy $File }
    catch {
        if ($_.Exception.Message -cne $Reason) { throw 'Unexpected privacy diagnostic' }
        Write-Output "REJECTED $Reason"
        return
    }
    throw 'Privacy check accepted an unsafe fixture'
}
$source = Join-Path $dir 'Sample.cs'
$dll = Join-Path $dir 'Sample.dll'
Set-Content $source 'public class Sample {}' -Encoding ascii
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:library /debug:pdbonly "/out:$dll" $source
if ($LASTEXITCODE) { throw 'Fixture compilation failed' }
$bytes = [IO.File]::ReadAllBytes($dll)
$reader = [Reflection.PortableExecutable.PEReader]::new([IO.File]::OpenRead($dll))
try {
    $record = @($reader.ReadDebugDirectory() | Where-Object Type -eq CodeView)
    if ($record.Count -ne 1) { throw 'Missing test record' }
    $offset = $record[0].DataPointer + 24
    $size = $record[0].DataSize - 24
} finally { $reader.Dispose() }
$fake = 'C:' + '\Users' + '\Fixture\A.pdb'
if ($size -le $fake.Length) { throw 'Use a longer test folder' }
[Array]::Clear($bytes,$offset,$size)
[Text.Encoding]::ASCII.GetBytes($fake).CopyTo($bytes,$offset)
[IO.File]::WriteAllBytes($dll,$bytes)
Assert-Rejection $dll 'Sample.dll - absolute CodeView path'
$zip = Join-Path $dir 'fixture.zip'
$archive = [IO.Compression.ZipFile]::Open($zip,'Create')
try { $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$dll,'Managed/Sample.dll') }
finally { $archive.Dispose() }
Assert-Rejection $zip 'Sample.dll - absolute CodeView path'
$fixture = Join-Path $dir 'Fixture-Setup.exe'
Set-Content $source 'public class Sample { public static void Main() {} }' -Encoding ascii
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo "/out:$fixture" "/resource:$zip,game" $source
if ($LASTEXITCODE) { throw 'Setup fixture compilation failed' }
Assert-Rejection $fixture 'Sample.dll - absolute CodeView path'
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo "/out:$fixture" $source
if ($LASTEXITCODE) { throw 'Incomplete fixture compilation failed' }
Assert-Rejection $fixture 'Fixture-Setup.exe - missing resources'
$plain = Join-Path $dir 'sample.bin'
[IO.File]::WriteAllBytes($plain,[Text.Encoding]::Unicode.GetBytes($fake))
Assert-Rejection $plain 'sample.bin - private string'
[IO.File]::WriteAllBytes($dll,[byte[]](77,90))
Assert-Rejection $dll 'Sample.dll - inspection incomplete'
Write-Output 'PRIVACY REJECTION TESTS OK'
