param(
    [string]$Unity='C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe',
    [string]$Destino=(Join-Path $env:TEMP ('KxMotos-QA-'+(Get-Date -Format 'yyyyMMdd-HHmmss')))
)
$ErrorActionPreference='Stop'
$projeto=(Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$alvo=[IO.Path]::GetFullPath($Destino)
if($alvo -eq $projeto -or $alvo.StartsWith($projeto+[IO.Path]::DirectorySeparatorChar)){throw 'Use uma cópia de QA fora do projeto de trabalho.'}
if(Test-Path (Join-Path $alvo 'Temp\UnityLockfile')){throw 'A cópia de QA está aberta no Unity.'}
New-Item -ItemType Directory -Path $alvo -Force | Out-Null
foreach($pasta in @('Assets','Packages','ProjectSettings','Tools')){
    & robocopy (Join-Path $projeto $pasta) (Join-Path $alvo $pasta) /E /NFL /NDL /NJH /NJS /NP | Out-Null
    if($LASTEXITCODE -gt 7){throw "Falha copiando $pasta"}
}
Copy-Item -Path (Join-Path $PSScriptRoot '*.cs') -Destination (Join-Path $alvo 'Assets\KxMotos\Scripts') -Force
Copy-Item -Path (Join-Path $PSScriptRoot 'Regressoes\*.cs') -Destination (Join-Path $alvo 'Assets\KxMotos\Editor') -Force
New-Item -ItemType Directory -Path (Join-Path $alvo 'Logs') -Force | Out-Null
$metodos=@('KxMotos.KxValidarOficina.Batch','KxTestePesCompleto.Batch','KxTesteReManual.Batch','KxAuditarGarupa.Batch','KxTesteCodecOficina.Batch','KxTesteAudioRua.Batch','KxTesteCameraTerreno.Batch','KxDiagnosticoCameraInput.Batch','KxDiagnosticoJogabilidade.Batch','KxDiagnosticoAudio.Batch','KxDiagnosticoMarchasAudio.Batch','KxTesteIntegracaoAudio.Batch','KxConferenciaModular.Batch','KxTesteGameplayOficina.Batch','KxMotos.KxTesteOficinaPosto.Batch','KxMotos.KxTesteGrau.Batch','KxMotos.KxTesteMolejo.Batch','KxMotos.KxTesteRua.Batch','KxMotos.KxTesteEfeitos.Batch','KxCompilarIOSOficina.Batch')
foreach($metodo in $metodos){
    $log=Join-Path $alvo ('Logs\'+$metodo+'.log')
    $argumentos=@('-batchmode','-force-d3d11','-projectPath',('"'+$alvo+'"'),'-executeMethod',$metodo,'-logFile',('"'+$log+'"'))
    if($metodo -eq 'KxTesteCameraTerreno.Batch'){$argumentos+='-verificarTerreno'}
    if($metodo -eq 'KxDiagnosticoCameraInput.Batch'){$argumentos+='-verificarCamera'}
    if($metodo -eq 'KxDiagnosticoJogabilidade.Batch'){$argumentos+='-verificarEstabilidade'}
    if($metodo -eq 'KxDiagnosticoMarchasAudio.Batch'){$argumentos+=@('-verificarMarchas','-escapesCompletos')}
    $p=Start-Process -FilePath $Unity -ArgumentList $argumentos -WindowStyle Hidden -Wait -PassThru
    if($p.ExitCode -ne 0){throw "$metodo falhou. Consulte $log"}
}
Write-Output "Validação concluída: $alvo\Logs. Rede entre processos é uma etapa separada; iOS físico não foi executado por este script."
