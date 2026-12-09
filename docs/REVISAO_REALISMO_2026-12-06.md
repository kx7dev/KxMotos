# Revisão de realismo — 06/12/2026

Escopo: chiado, escapamentos, contato do piloto/garupa, ré manual e regressões de câmera/personalização. A implementação preserva a física existente e os estalos do módulo Athlon. O editor de trabalho do usuário não foi encerrado; autoria e testes rodaram em uma cópia isolada.

## Causas e alterações

### Áudio

O chiado tinha duas fontes confirmadas em `Assets/KxMotos/Scripts/EngineAudio.cs`: ruído branco de combustão com envelope longo, que virava uma camada contínua em RPM alto, e admissão forte em banda alta, inclusive durante o corte. Corrigida a geração: turbulência limitada em frequência, envelope mais curto e admissão de menor intensidade ligada aos pulsos. A correção não consiste em abaixar o volume geral.

Nos ensaios offline a 48 kHz, o RMS residual durante o corte caiu de **23,18 a 27,07 dB**, conforme moto/escape original ou cano. O RMS sob carga foi preservado aproximadamente (XJ6 original: 0,3574 → 0,3562). Arquivos antes/depois, picos e fração de energia em alta frequência ficam em `Logs/realismo/audio_antes` e `audio_depois`. Essa medida quantifica o ruído gerado; não substitui escuta humana ou medição acústica de uma moto real.

A cadência permanece individual: CG125, PCX e Twister monocilíndricas; CB500X bicilíndrica; XJ6F e S1000RR quatro cilindros. Não há tricilíndrica no catálogo atual. Os 61 estados de escape mantêm o motor de origem e aplicam o perfil de timbre correspondente. A fórmula dos estalos Athlon foi preservada. Os geradores específicos de turbina/alívio permanecem sem emissão; o cálculo de desempenho do turbo foi preservado.

### Geometria e encaixes

Foram corrigidos no Blender os 11 escapes autorais de rua, em três LODs: Fortuna, Torbal, Jeskap, Coyote, Pro Tork, Dore, Gemoto, curto, artesanal, direto e cano. São estilos do catálogo, sem alegação de licença ou reprodução oficial dessas marcas.

A troca de eixos refletia as malhas e algumas normais internas eram invertidas pelo recálculo indiscriminado. O chanfro também deixava o lábio e o duto em planos diferentes. A autoria agora mantém winding correto, continuidade da borda e parede interna de comprimento completo; os silenciadores têm defletor recuado com furo e os canos mantêm abertura com espessura. A espessura radial dos formatos hexagonal/triangular também foi corrigida. Os seis escapes originais receberam internos dimensionados pelos pontos documentados de suas saídas; a CB500X conserva as duas saídas. O cone de fechamento provisório de `ExhaustFx` foi removido: a geometria pertence à peça.

A matriz revelou 197 falhas de contato do calçado com os encaixes anteriores. As entradas de ponteira foram reposicionadas por chassi e os tubos retos foram substituídos por seis coletores curvos, ocos e com fixações coerentes com os pontos do projeto. Os 49 encaixes de escapes alternativos usam essas autorias individuais.

As frentes compactas nativas de XJ6F, PCX, CB500X e BMW tiveram a junção inferior preservada e receberam espessura de 2 mm no Blender, mantendo UVs/normais. A antiga redução de profundidade era aplicada também à borda de encaixe, abrindo a frente. A ferramenta registra a versão/marcador para não solidificar novamente uma malha já tratada. Foram processadas 70 referências de malha dessas quatro opções.

### Piloto e garupa

`RiderPes.cs` mede a sola real do Mozo_x durante a autoria e resolve o tornozelo por IK a partir do contato. Cada moto possui quatro contatos, incluindo diferenças reais de altura entre lados. As poses por escape permitem rotação limitada, inclinação de até 8° e deslocamento de até 2 cm dentro do apoio. A busca usa os vértices reais do calçado e os extremos da suspensão; uma peça que invade o apoio exige correção de geometria.

O player **não faz busca de triângulos** nem lê bone weights: usa as medidas em `Resources/Piloto/contatos_mozo.json` e as poses assadas nos seis perfis. Trocar o escape seleciona automaticamente a pose correspondente. Escapes alternativos sem calibração válida não ficam disponíveis. Avatar novo exige autoria e validação próprias.

A inspeção visual revelou apoios ausentes/dobrados nos modelos base. A XJ conserva as pedaleiras traseiras nativas; os demais chassis recebem conjuntos de apoio abertos com braços, dobradiças, parafusos e borracha em três LODs. A PCX também recebe a superfície de seu piso antes aberta. Esses conjuntos são fixados ao chassi e não desaparecem ao trocar o escape. As dimensões são calibrações feitas sobre as malhas do projeto, não medidas de CAD dos fabricantes.

A garupa agora acompanha a orientação global da moto mesmo estando fora da hierarquia do veículo. O tronco se antecipa no grau e a cabeça tem correção angular limitada. As mãos usam um IK de cintura/alça, separado dos offsets do guidão. A cintura é medida na coluna do piloto; a coluna da garupa também participa do alcance, com rotação limitada e suave, mantendo comprimentos de braços e contato do quadril no banco. O alcance é conferido para cada braço separadamente, pois a média dos ombros deixava uma mão esticada demais nas curvas. O cache do piloto é revalidado quando ele deixa de conduzir aquela moto, evitando seguir um personagem que mudou de garupa.

### Ré manual e câmera

A ré prepara os pés antes de aplicar impulso; não usa aceleração do motor. A força humana é limitada pela massa e pelo apoio efetivo, com limite de velocidade para o impulso, preservando a gravidade em rampas. Os pés alternam passos com contato fixo no mundo, acompanham a normal do piso e terminam o passo ao parar. Apoios inalcançáveis, saltos, grau, queda, reset e troca de moto limpam a sustentação. O quadril/tronco acompanham o esforço e a cabeça olha para trás conforme a direção. Intenção e fase são replicadas no pacote `RiderNet`, sem aumentar o formato de rede.

Foram preservadas e retestadas as correções recentes de câmera: horizonte independente da inclinação física, altura estável, tratamento de salto/pouso, rejeição de picos de entrada e pinça separada de órbita. A câmera e o desgaste de rabeta passam por regressões; não foi reintroduzida oscilação de suspensão na câmera.

## Resultados executados

A consolidação final e os hashes da entrega são registrados após a última compilação, nas seções abaixo.

| Verificação | Execução | Resultado |
|---|---:|---|
| Catálogo e referências | 104 alternativas compatíveis em 6 motos | 0 falhas estruturais |
| Montagem, desmontagem e restauração | 329 verificações | 0 falhas |
| Gameplay controlado/PhysX | 174 configurações individuais × 19 verificações = 3.306 | 0 falhas |
| IK, joelhos e orientação da garupa | 61 estados de escape × 9 poses × 4 pés = 2.196 | 0 falhas |
| Distância calçado/escape no Blender | 2.196 pés/montagens/poses | 0 falhas nos critérios amostrados |
| Superfície sob contato da sola | 24 apoios individuais | 0 falhas; tolerância vertical/superfície de 8 mm |
| Normais/parede interna de escapes autorais | 33 LODs, 528 raios | 0 falhas |
| Ré manual | 54 verificações, 6 motos | 0 falhas |
| Áudio/transmissão | 4.974 fases, todas as marchas manuais e faixas CVT, 61 estados de escape | 0 falhas |
| Corte, fila de eventos e retomada | 12 cenários, Athlon ligado/desligado | 0 falhas |
| Identidade/cadência por motor e perfil | 61 estados moto/escape | 0 falhas |
| Integração de entrada, motor e ponteira | 58 sequências | 0 falhas |
| Medição de ruído | 24 sinais antes + 24 depois, 48 kHz | Resíduos de corte reduzidos conforme descrito |
| Câmera, suspensão e desgaste | 36 verificações | 0 falhas |
| Mouse, toque, foco e pinça via Input System | 7 cenários | 0 falhas |
| Regressões de oficina/posto, grau, molejo, rua e efeitos | 33 + 62 + 10 + 15 + 16 = 136 | 0 falhas |

As nove poses de contato são parada, curva esquerda/direita, grau a 75°, RL a −35°, compressão/extensão da suspensão e orientação global a ±90°. O teste de ré inclui preparação, impulso, contato fixo, reset, ausência de chão, salto, fase remota, normal de rampa a 15° e rejeição de apoio inalcançável.

Os testes de transmissão usam os controladores reais, velocidade de roda imposta e renderização DSP offline em 48 kHz. Os cenários cobrem aceleração, subida/redução de marchas, embreagem, corte e reabertura. Não equivalem a pilotagem manual nem a gravação da saída acústica do computador. As capturas de callback do player são registradas separadamente abaixo.

## Arquivos e reprodução

Código principal alterado nesta revisão:

- `Assets/KxMotos/Scripts/EngineAudio.cs`: fontes de ruído/envelopes.
- `Rider.cs`, `RiderPes.cs`, `RiderPillion.cs`, `RiderNet.cs`: apoio, postura, garupa, ré e replicação de fase.
- `MotoController.cs`: preparação/impulso da ré.
- `MotoOficinaPerfil.cs`, `MotoMontagem.cs`, `PecaArticulada.cs`: contatos, poses assadas, apoios, interiores e montagem/articulação.
- `ExhaustFx.cs`: retirada do fechamento geométrico provisório.
- `Assets/KxMotos/Editor/KxValidarOficina.cs`: calibração/recursos obrigatórios e consistência.
- `Assets/KxMotos/Resources/Pecas`: perfis, encaixes, coletores, interiores, apoios e frentes corrigidos.
- `Assets/KxMotos/Resources/Piloto/contatos_mozo.json`: medidas reais assadas do calçado.
- `Assets/KxMotos/Art/OficinaRua` e `ArtSources/OficinaBR`: malhas de exportação e fontes Blender.
- `Tools/Oficina`: autoria, testes de contato/apoios/ré/player, preservação de campos em regeneração e runner de regressões.

A lista exata de arquivos novos/alterados nesta etapa, tamanhos e SHA-256 é gerada em `Logs/realismo/arquivos_e_hashes.csv`, comparando a entrega anterior registrada às 17h20. A árvore contém trabalho anterior que não foi revertido nem confundido com esta etapa. O procedimento reproduzível está em `Tools/Oficina/REALISMO.md`; `Validar-Oficina.ps1` não executa implicitamente testes entre processos nem iPhone físico.

## Limites e pendências explícitas

- Os 174 casos são alternativas individuais, incluindo original/sem peça, e os 61 estados de escape. **Não foi executado o produto cartesiano de todas as categorias**, todos os avatares nem uma sessão manual para cada combinação. Essas combinações cruzadas não recebem aprovação por inferência.
- A auditoria Blender testa distâncias e lado da normal nos vértices reais dos calçados; não é detector universal de interseção entre todos os triângulos, em qualquer queda ou colisão possível. Os contatos medidos não certificam toda a malha base ou todas as roupas em todas as poses.
- O som permanece síntese autoral por motor/perfil. Não foram adicionadas gravações reais de fabricantes, feita escuta humana, comparação acústica em campo ou certificação de fidelidade sonora. As amostras WAV ficam disponíveis para ouvir.
- Testes físicos em iPhone foram dispensados pelo usuário nesta etapa. Compilação C# não valida Xcode, IL2CPP, Metal, toque/áudio do aparelho, consumo de bateria ou FPS no dispositivo.
- Os testes multiplayer são localhost entre processos reais. Não validam Relay/internet, perdas reais de rede ou sessão PC–iPhone.
- Não foi feito benchmark de desempenho em um conjunto de PCs/iPhones. A implementação evita busca geométrica em runtime, reutiliza assets/materiais e inclui três LODs nos novos apoios/escapes; isso não constitui garantia de uma taxa de quadros específica.
- Os créditos existentes identificam restrições não comerciais nos modelos base XJ6F/BMW e licenças distintas nos demais. As novas autorias de escapes/coletores/apoios não substituem a licença dos modelos base nem concedem direitos sobre o dump do PG2. A entrega não é uma liberação comercial de assets de terceiros.

Não há declaração de “zero bugs” universal nem de conclusão de validações que não foram executadas. Os resultados acima aprovam os critérios e cenários descritos, com os limites informados.
