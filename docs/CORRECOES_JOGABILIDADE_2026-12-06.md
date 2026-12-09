# Câmera, áudio e travadas — 06/12/2026

Implementação local no Unity 6000.6.12f1, Windows x64. Evidências reproduzíveis em `Logs/revisao_oficina/jogabilidade`. O teste físico de iOS foi dispensado pelo usuário nesta etapa.

## Câmera que ficava no alto

O código aceitava 60° de órbita vertical e consumia o delta do mouse imediatamente após prender novamente o cursor. Eventos do Input System reproduziram a mudança indevida de enquadramento ao recuperar foco. A pinça também somava o deslocamento do primeiro dedo à órbita.

`ChaseCamera.cs` agora descarta as primeiras duas leituras após foco, troca de bloqueio do cursor ou interface, ignora movimentos impossíveis, bloqueia entrada sem foco e separa pinça de arraste. A perseguição limita a órbita vertical a −10°/24° e zoom a 0,5/1,65. Estados antigos acima desse limite são corrigidos sem respawn. A órbita horizontal continua disponível e não retorna sozinha.

Sete verificações de entrada passaram, usando eventos reais de mouse/toque do Unity Input System: recuperação do foco, órbita intencional, perda do foco, salto de coordenadas, pitch antigo, fechamento de interface e pinça. **Não foi automatizado Alt+Tab nativo do Windows.**

Nas seis motos, o salto controlado de 1,7 m produzia amplitude vertical de câmera de 1,68128 m. Depois da correção da referência de altura à rua, a amplitude medida foi 0,00000 m nesse ensaio. FOV e distância não variam pela velocidade. Primeira pessoa usa referência fixa, independente dos ossos animados. A rotação ocorrida no ar é absorvida pelo offset de órbita ao pousar, evitando o salto de enquadramento.

## Corte e retomada do motor

A PCX tinha uma falha confirmada: o limitador aguardava o giro cair abaixo da retomada, mas o CVT acoplado à roda mantinha o giro acima desse limiar. O banco registrou 2.000 ms contínuos de ignição cortada. `UpdateCvt` agora libera também pelo temporizador, mantendo as condições anteriores de RPM e acelerador.

O estado sonoro local é publicado a cada passo de física, sem depender da atualização visual. A rede envia acelerador real e corte em campos separados. Guardar, desligar e ligar publicam imediatamente o estado correspondente. O DSP preserva a fase durante cortes/trocas, aplica envelopes de ignição de 3,5/9 ms e limita a fila de estalos a quatro eventos. Isso evita modulação duplicada e estouros atrasados. O caráter dos estalos do Athlon foi preservado.

Validações executadas:

| Ensaio | Cobertura | Resultado |
|---|---|---|
| Banco de transmissão + DSP de 48 kHz | 61 perfis moto/escape, Athlon ligado/desligado, todas as marchas manuais e CVT da PCX | 4.974 fases, zero falhas |
| Integração em Play Mode | Seis motos reais; MotoInput, ReadInput, UpdateEngine, UpdatePops, ExhaustFx e DSP | 58 sequências, zero falhas |
| Corte/retomada e estados especiais | Seis motores × Athlon ligado/desligado, taps, fila saturada, guardar, desligar/ligar e flags de rede | 12 sequências, zero falhas |
| Identidade e escape | Cadência de combustão, RMS, pico, DC e amostras não finitas | 61 perfis, zero falhas |

O banco percorre aceleração sob carga, freio-motor, retomada, puxar/soltar embreagem, corte acoplado, soltar/reacelerar, subida e reduzida. A velocidade da roda é imposta para tornar os casos reproduzíveis; não é medição de uma pilotagem humana. PCX tem faixas contínuas de CVT, sem marchas manuais fictícias.

CSV por fase: `jogabilidade/marchas/matriz_depois.csv`. Gravações WAV de cada moto com escape original, com/sem Athlon, ficam na mesma pasta. Os outros escapes também passaram pelo DSP, com métricas por caso no CSV. O maior salto de amostra é registrado, mas não é um atestado de ausência de cliques auditivos. O teste de integração verifica referências dos clipes de estalo; a renderização offline não captura o mix espacial de PlayOneShot nem a saída do dispositivo. **Não houve escuta humana, gravação do dispositivo, teste de alto-falantes/fones ou certificação de autenticidade acústica.**

## Travadas e aparência de reset

No ensaio de salto não houve incremento de `ResetSequence`: a moto aparentava reiniciar porque o visual continuava preso à rua por raios longos e saltava quando perdia alcance. O maior deslocamento visual era 0,39487 m/quadro; caiu para no máximo 0,11214 m/quadro no mesmo ensaio. `MotoSuspensao` distingue rua vista pelo raio de contato efetivo do pneu; `UpdateGroundVisual` deixa de prender a moto no chão quando está no ar. `RiderMolejo` usa posição física e limiar coerente com deslocamento/velocidade para detectar teleporte.

Também foi medido custo síncrono de corte da rabeta: médias de 26–83 ms por atualização e pico de 220,819 ms na XJ6F. O cálculo passou para tarefas com no máximo dois workers; leitura e aplicação de Mesh continuam na thread principal. Há uma tarefa por moto, coalescência do desgaste, cancelamento sem espera ao desmontar, invalidação ao reativar e reaproveitamento das superfícies não atingidas. O preparo local é distribuído antes do primeiro desgaste. Os CSVs `custos_desgaste_antes.csv` e `custos_desgaste.csv` registram a diferença de CPU. Isso não constitui medição de FPS mínimo, memória ou bateria em iPhone.

Todos os modelos passaram pelos casos de salto, recuperação de órbita alta, pouso com yaw em terceira/primeira pessoa, apoio do pneu e cancelamento/reativação do desgaste. Revisão independente de código não identificou nova falha material nesses fluxos. Os limites de teste acima continuam aplicáveis.

## Reprodução

Helpers em `Tools/Oficina`: `KxDiagnosticoCameraInput`, `KxDiagnosticoJogabilidade`, `KxDiagnosticoAudio`, `KxDiagnosticoMarchasAudio`, `KxTesteIntegracaoAudio` e `KxTesteAudioRua`. Execute via `-executeMethod <classe>.Batch` numa cópia isolada, com `-verificarCamera`, `-verificarEstabilidade` ou `-verificarMarchas -escapesCompletos`, conforme o helper. `Validar-Oficina.ps1` contém a sequência atualizada; as execuções desta revisão foram feitas por comandos equivalentes, não por uma execução integral desse script.

O inventário final, a matriz de peças, os resultados de rede/regressão e os hashes estão no [relatório integrado](REVISAO_OFICINA_2026-12-06.md). A compilação C# para iOS no Windows passou; Xcode, IL2CPP, Metal e aparelho físico não foram testados.
