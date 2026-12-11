# Bancada do MOLEJO

No editor, **KxMotos → Molejo → Diagnóstico no Play Mode** mostra o esqueleto, os pontos de apoio, os erros medidos e as entradas físicas no referencial do chassi. O campo **Ocupante** permite acompanhar qualquer `Rider`. Sem seleção, a janela acompanha o piloto local. **Pose anterior** alterna o sistema aplicado aos ocupantes durante o Play Mode. Os perfis podem ser trocados na Central MOLEJO do jogo.

## Ensaios reproduzíveis

Use o Unity informado em `ProjectSettings/ProjectVersion.txt`. As rotinas batch abrem o jogo em uma cópia de QA e gravam o resultado sem interação. O caminho absoluto passado a `-kxSaida` permite coletar os arquivos fora dessa cópia.

```powershell
$unity = 'C:/Program Files/Unity/Hub/Editor/6000.6.12f1/Editor/Unity.exe'
$qa = 'C:/caminho/KxMotos-QA'
$resultados = 'C:/caminho/resultados-molejo'
& $unity -batchmode -projectPath $qa -executeMethod KxMotos.KxTesteCorpoSolto.Batch `
  -logFile "$resultados/editor.log" -kxSaida $resultados -kxFps 60 -kxFotos
python Tools/Molejo/analisar.py "$resultados/corpo.csv" --validar --saida "$resultados/resumo.csv"
```

- `-kxMotos 0,5` limita a execução à XJ6F e à S1000RR. Sem filtro, a bancada usa as motos disponíveis no jogo.
- `-kxFases grau,quebrao,salto,garupa` seleciona as fases. O roteiro completo inclui as duas câmeras, teleporte, respawn, ré, suspensão e garupa.
- `-kxFps 30`, `60`, `90` e `120` controlam o intervalo simulado de renderização. `-kxFpsVariavel` reproduz uma sequência determinística de taxas. O passo físico do jogo permanece em 100 Hz.
- `-kxAntigo` ativa a pose anterior no editor. Compare os CSVs das duas execuções com `python Tools/Molejo/analisar.py antes/corpo.csv depois/corpo.csv`.
- `-kxFotos` grava três instantes de cada fase em dois ângulos externos. Em primeira pessoa, também registra a renderização 16:9 da câmera do jogo. `-kxVideo` grava um quadro em cada dois.
- `-kxGarupa` inclui passageiro durante o roteiro. Na fase `garupa`, o ocupante sobe, desce e retorna à moto durante o ensaio.
- `-kxRemotos 14` cria catorze motos e pilotos remotos além do jogador local. A bancada fornece snapshots a 20 Hz sem transporte, para medir a carga da pose e do solver. A rotina do codec de rede é independente.
- `KxMotos.KxTesteMolejoCorporal.Batch` testa o núcleo procedural. Passe o arquivo de saída em `-kxSaida`, por exemplo `molas.txt`.
- `KxMotos.EditorTools.KxTesteMontar.Batch` testa a montagem e a desmontagem existentes. Use `-kxGarupa -kxSemFotos` para incluir um passageiro sem gravar quadros.

## Como interpretar

O CSV registra 20 ossos no referencial da moto, posições e ângulos da câmera, duração do quadro, observações do garupa e erros dos apoios. A máscara identifica o pé que está apoiado no asfalto ou em transição. Esses instantes ficam fora da métrica de erro da pedaleira.

A validação verifica, entre outros critérios, extensão de segmento de até 1 mm, erro P95 de apoio ativo de até 4 mm, pior caso de até 15 mm em mão ou pé do piloto e até 18 mm nos apoios do passageiro. Na linha de base, os contatos ativos mantiveram erro abaixo de 1 mm. As margens separam pequenas diferenças da pose interpolada de perdas de apoio visíveis. A medição do banco usa as amostras de pele e a superfície medida quando elas existem. A folga positiva é informada no resumo para revisão visual, especialmente nas transições de parada e de ré.

`molejo_ms` e `pose_ms` medem os marcadores `KxMotos.MolejoCorporal` e `KxMotos.PoseOcupante` por quadro. São tempos de CPU agregados dos ocupantes instrumentados, vindos do Editor. As duas colunas de contagem permitem saber quantas chamadas compõem cada amostra.
