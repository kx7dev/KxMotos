# Converte arquivos binários do RAGE (ymap, ytyp, ydr, ydd, ytd, ybn, yft) em XML do CodeWalker (CWXML),
# usando a biblioteca do próprio CodeWalker (CodeWalker.Core.dll, .NET Framework 4.7.2).
# Uso: powershell -File cw_xml.ps1 -CodeWalker <pasta> -Saida <pasta> -Lista <txt com um arquivo por linha> [-Nomes <txt de nomes>]
param([string]$CodeWalker, [string]$Saida, [string]$Lista, [string]$Nomes = "")
$Arquivos = [IO.File]::ReadAllLines($Lista) | Where-Object { $_ }
$ErrorActionPreference = "Stop"
[void][Reflection.Assembly]::LoadFrom((Join-Path $CodeWalker "CodeWalker.Core.dll"))
# nomes conhecidos (arquivos e arquétipos do pacote): o XML sai com nomes em vez de hash_XXXX
if ($Nomes -and (Test-Path $Nomes)) { foreach ($n in [IO.File]::ReadAllLines($Nomes)) { if ($n) { [void][CodeWalker.GameFiles.JenkIndex]::Ensure($n); [void][CodeWalker.GameFiles.JenkIndex]::Ensure($n.ToLowerInvariant()) } } }
New-Item -ItemType Directory -Force $Saida | Out-Null
$ok = 0; $falhas = 0
foreach ($f in $Arquivos) {
  try {
    $data = [IO.File]::ReadAllBytes($f)
    $entry = [CodeWalker.GameFiles.RpfFile]::CreateResourceFileEntry([ref]$data, 0)
    $entry.Name = [IO.Path]::GetFileName($f); $entry.NameLower = $entry.Name.ToLowerInvariant()
    $data = [CodeWalker.GameFiles.ResourceBuilder]::Decompress($data)
    $base = [IO.Path]::GetFileNameWithoutExtension($f)
    $pasta = Join-Path $Saida $base
    $fn = ""
    $xml = [CodeWalker.GameFiles.MetaXml]::GetXml($entry, $data, [ref]$fn, $pasta)
    if ([string]::IsNullOrEmpty($xml)) { throw "XML vazio" }
    [IO.File]::WriteAllText((Join-Path $Saida $fn), $xml)
    $ok++
  } catch { $falhas++; Write-Output ("FALHA " + $f + " : " + $_.Exception.Message) }
}
Write-Output "convertidos=$ok falhas=$falhas"
