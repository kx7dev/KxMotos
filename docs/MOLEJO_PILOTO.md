# Molejo do piloto — referência Projeto Grau 2

## Origem confirmada

Foi analisado `ArcadeBP_Pro.BikerAnimationController` no mesmo `libil2cpp.so` ARM64 fornecido para a física. SHA-256: `9e6d77ac3ae48f1f3773e6fc6799830d86467c069dbe39b84a546c5492bf13b4`.

| Método | RVA |
| --- | --- |
| Construtor e valores iniciais | `0x2E0F9A4` |
| Amostragem da aceleração e pouso | `0x2E0EB20` |
| Avanço analítico do molejo | `0x2E09F4C` |
| Alvos de inclinação | `0x2E09DEC` |
| Contrapeso do corpo no grau | `0x2E0C9D8` |
| Aplicação do molejo aos alvos | `0x2E0E53C` |

O projeto exportado não contém as implementações desses scripts. As fórmulas foram recuperadas com Ghidra e conferidas com disassembly; o construtor, a mola e o contrapeso foram executados em Unicorn para obter referências numéricas. Nenhum APK ou código de inicialização do jogo foi executado pelo emulador.

## Comportamento aplicado

- Mola analítica de **2,2 Hz**, amortecimento **0,45**, intensidade **1**. Sem oscilação periódica inventada em repouso (`gingaAmplitude` original é zero).
- Aceleração do Rigidbody amostrada no passo da física, sem derivar a posição do modelo animado. Filtro de 0,05 s; passa-alta lateral de 0,6 s e vertical de 0,35 s. Isso permite o balanço na entrada da curva e o retorno ao assentar a curva.
- Alvo da mola em metros: `(-0,025 × lateral, -0,03 × vertical, -0,04 × longitudinal) / 9,81`.
- Limite suave por `tanh`, escala de 0,06 m; o quadril recebe 35% do deslocamento. Arfagem até 12°, rolagem até 10° e aceno da cabeça até 8°.
- Na queda livre, a gravidade é retirada da aceleração sentida. O pouso após 0,12 s no ar injeta compressão; o filtro vertical aguarda 0,15 s para assentar.
- Nas curvas, o quadril se desloca com a inclinação. A referência usa 0,2 m para o deslocamento máximo, 20° para a rotação do quadril, 10° na coluna, contrapeso normal de 16° e peito para frente até 15° com expoente 1,5. A normalização usa `BikeSettings.maxLeanAngle = 40°`, confirmado no construtor.
- No grau, o contrapeso varia de 16° a 30°, acompanha o roll e projeta a inclinação 0,1 s à frente. A velocidade de roll libera a inclinação mínima durante a troca de lado, permitindo atravessar o centro sem pular. O molejo de aceleração fica com 25% da intensidade; na primeira pessoa, com 40%.

`MolejoPG2` contém a amostragem e a mola; `ContrapesoPilotoPG2`, a conta do contrapeso. `RiderMolejo` conecta esses estados à moto e fornece alvos suavizados ao `Rider`.

O retarget respeita a hierarquia deste personagem: a rotação lateral herdada do quadril é descontada da coluna, e o roll é aplicado no eixo da moto para não torcer os ombros. Mãos e pés são resolvidos **depois** do movimento do corpo. A geometria das mãos e dos dedos permanece a mesma. As posturas longitudinais, limites de alcance e proteções contra entrar no tanque continuam adaptadas às medidas dos seis modelos do KxMotos; os alvos serializados completos do rig original não foram recuperados.

As proteções posteriores para cabeça/pescoço em grau acima de 90°, tronco em curvas extremas e alcance das escápulas estão documentadas em `GRAU_DE_RUA.md`. Elas adaptam o resultado ao nosso esqueleto sem alterar os núcleos matemáticos comparados com ARM64.

O estado é limpo ao trocar de estado do piloto, desativar o componente, resetar a moto ou teleportar. No online, a velocidade recebida é suavizada antes de derivar sua aceleração, pois os pacotes chegam a 20 Hz. Não há alteração do protocolo de rede nem do torque da moto.

O ajuste de alcance dos ombros também foi corrigido: ele para quando inclinar mais começa a afastar o ombro da manopla. Antes, numa curva da S1000RR, a busca podia continuar até o fim e fazer a coluna saltar aproximadamente 17,5° entre quadros. O encaixe longitudinal agora acompanha o alvo com as respostas 5/20 do rig de referência, antes de acrescentar a mola inercial; mãos e pés continuam sendo resolvidos por último.

## Validação reproduzível

No editor, fora do Play: **KxMotos → Teste do molejo do piloto**. Batch:

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe' `
  -batchmode -nographics -projectPath (Get-Location).Path `
  -executeMethod KxMotos.KxTesteMolejo.Batch -quit -logFile Logs/molejo_unity.log
```

O relatório fica em `Logs/teste_molejo.txt`; o processo retorna 0 quando passa. As referências em `Tools/AnalisePG2/golden_molejo_arm64.json` incluem aceleração, freada, curva, impacto e troca de contrapeso do grau. O ensaio ARM64 da mola recebe acelerações **já filtradas**, consulta de primeira pessoa falsa e parâmetros do construtor original, com molejo ativado explicitamente. As substituições estão declaradas no script.

```powershell
python Tools/AnalisePG2/golden_molejo_arm64.py 'CAMINHO/libil2cpp.so' Logs/golden_molejo.json
python Tools/AnalisePG2/preparar_ghidra.py 'CAMINHO/libil2cpp.so' 'CAMINHO/script.json' Logs/molejo_simbolos --classe BikerAnimationController
```

Os testes também verificam 30/60/120 FPS, orientação do chassi, curva constante, queda livre, pouso, reset, pausa e reduções de intensidade. Os 62 testes anteriores da física continuam disponíveis em **KxMotos → Teste do grau**.

Resultado local em 06/12/2026: **10 testes do molejo e 62 da física passaram**. As seis motos passaram no roteiro do esqueleto; maior erro de pulso de 1,71 mm, apoios dos pés estáveis e maior passo da coluna de 4,84° por quadro. O build Windows no Unity 6000.6.12f1 terminou com zero erros. Relatórios e prévia ficam em `Logs` (fora do Git).

Para repetir a conferência dos modelos, use uma **cópia isolada do projeto**, copie `Tools/AnalisePG2/KxCapturaMolejoLocal.cs` para `Assets/KxMotos/Scripts` dessa cópia e execute `-batchmode -force-d3d11 -executeMethod KxCapturaMolejoLocal.Batch`, sem `-quit` e sem `-nographics`. O helper entra em Play e encerra sozinho, usa preferências separadas e gera `Logs/molejo_visual`. Ele dirige poses controladas por 240 quadros em cada moto, mede o erro dos pulsos até os alvos efetivamente usados pelo IK e a variação dos apoios dos pés, com tolerância de 2 mm. Também falha se a coluna saltar mais de 12° por quadro nesse roteiro a 30 FPS. `-somenteS1000` restringe o roteiro à esportiva. As imagens são renders do jogo; esse ensaio não é uma gravação de pilotagem livre. Remova o helper da cópia antes de compilar o player.
