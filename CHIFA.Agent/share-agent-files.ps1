<#
  Publish step (see PublishAgentForService in CHIFA.Pro.csproj): removes from agent\ every file that is
  byte-identical to the one next to SmartCHIFA.exe, and lists them in shared-files.txt. install-agent.ps1 copies
  them back from the SmartCHIFA folder, so the package carries one copy instead of two (~19 MB).
  .NET calls only: started from PowerShell 7, Windows PowerShell inherits a PSModulePath where cmdlets such as
  Get-FileHash fail to load.
#>
param([Parameter(Mandatory)][string]$AgentDir)

$ErrorActionPreference = 'Stop'
$AgentDir = $AgentDir.TrimEnd('\', '/')
$appDir = [IO.Path]::GetDirectoryName($AgentDir)
$keep = @('appsettings.json', 'install-agent.ps1', 'shared-files.txt')
$sha = [Security.Cryptography.SHA256]::Create()
function Get-Sha([string]$path) { [Convert]::ToBase64String($sha.ComputeHash([IO.File]::ReadAllBytes($path))) }

$shared = New-Object System.Collections.Generic.List[string]
foreach ($path in [IO.Directory]::GetFiles($AgentDir)) {
    $name = [IO.Path]::GetFileName($path)
    if ($keep -contains $name -or $name -like 'CHIFA.Agent.*') { continue }
    $twin = [IO.Path]::Combine($appDir, $name)
    if (-not [IO.File]::Exists($twin) -or (Get-Sha $path) -ne (Get-Sha $twin)) { continue }
    [IO.File]::Delete($path)
    $shared.Add($name)
}
[IO.File]::WriteAllLines([IO.Path]::Combine($AgentDir, 'shared-files.txt'), $shared)
[Console]::WriteLine("agent: $($shared.Count) files shared with the app folder")
