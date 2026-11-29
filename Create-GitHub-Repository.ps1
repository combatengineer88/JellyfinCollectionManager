param([string]$Name = 'JellyfinCollectionManager')
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
function Check { if ($LASTEXITCODE -ne 0) { throw 'Command failed; review output before retrying.' } }
if (!(Get-Command gh -ErrorAction SilentlyContinue) -or !(Get-Command git -ErrorAction SilentlyContinue)) { throw 'Install Git and GitHub CLI first.' }
gh auth status
if ($LASTEXITCODE -ne 0) { gh auth login; Check }
if (Test-Path .git) { throw 'Existing Git repository detected. Use its existing remote instead.' }
git init -b main; Check
git add -- .gitignore .github *.cs *.csproj *.cmd *.ps1 README.txt README.md; Check
git commit -m 'Initial v1.7.0 preview'; Check
gh repo create $Name --private --source . --remote origin --push; Check
gh repo view --web
