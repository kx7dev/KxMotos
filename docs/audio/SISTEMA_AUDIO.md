# Sistema de áudio das motos: arquitetura, testes e limites

Atualizado em 2026-12-10. Complementa `docs/AUDIO_REFERENCIAS.md` (fontes), `docs/EFEITOS_ESCAPAMENTO.md` (pipocos) e as fichas por moto em `docs/audio/motos/`.

## Princípio

Todo o som de moto é **sintetizado em tempo real** a partir da física. Não há gravações de terceiros no projeto. Cada moto tem a sua ordem de ignição, e cada escapamento muda a resposta acústica (bandas, abertura, ressonância), não só o volume. Os WAV da bancada são **renders de referência** do mesmo sintetizador, para escuta e comparação; o jogo não os carrega.

## Componentes

| Camada | Arquivo | O que faz |
|---|---|---|
| Combustão + escape | `Scripts/EngineAudio.cs` | Pulsos por evento de ignição (intervalos reais em graus), coletor, ressonâncias de volume e tubo, silencioso que abre com carga, admissão, corte de ignição com envelope assimétrico, pipocos (fila limitada), **Doppler na cadência** (novo) |
| Perfis de motor e escape | `Scripts/MotoSomPerfis.cs` | 9 motores (os 7 alvo + CG 125 + PCX) e 13 escapes do catálogo |
| Ficha | `Scripts/MotoFisica.cs` | Giro de lenta/corte, marchas, timbre e, **novo**: `Quickshifter`, `Autoblip`, `ProtecaoVento`, `CoroaDentes`, `Cravos`, `ArrefecimentoLiquido`, `Abs` |
| Pipocos | `Scripts/EstalosEscape.cs`, `ExhaustFx.cs`, `SomPonteira.cs` | Pipocos só com condição mecânica: desaceleração, redução, corte; mais com escape esportivo; chama sincronizada |
| Veículo (**novo**) | `Scripts/Audio/MotoSomVeiculo.cs` + `MotoSomVeiculoDsp.cs` | Pneus por roda e superfície, corrente/coroa, ventoinha, arrasto na queda e eventos: engate, ponto morto, folga, aterrissagem do grau, suspensão, impactos por material, descanso, chave, motor de partida, metal esfriando. Também LOD, Doppler e oclusão das motos remotas |
| Mixagem (**novo**) | `Scripts/Audio/KxSomMix.cs`, `Scripts/HudSom.cs` | 9 volumes salvos (geral, motor próprio, escape, outras motos, pneus, mecânica, ambiente, colisões, voz), qualidade Baixa/Média/Alta/Ultra, áudio espacial, mudo. Menu: Pausa ▸ SOM |
| Bancada (**novo**) | `Editor/KxBancadaAudio.cs` | Dinamômetro virtual, masters WAV, comparação de escapes, testes automatizados, custo de DSP |

Uma moto usa **duas AudioSources**: o motor e a camada de veículo. A buzina (`HudNovo`) e o estalo da ponteira (`ExhaustFx`) são as exceções que já existiam.

## Origem de cada parâmetro (física → som)

- **Giro, acelerador, carga, corte:** `MotoController.AtualizarEstadoAudio`. A carga é 0,18 em ponto morto, com embreagem puxada ou no ar, e 0,45–1 em marcha. O giro vem da simulação do motor, nunca da velocidade.
- **Autoblip:** acontece na redução sem embreagem quando a ficha tem `Autoblip`. A acelerada também vai pela rede (`MotoNet.throttle`).
- **Contato dos pneus:** `Grounded` e `Wheelie`. No grau, a roda da frente não soa; a de trás continua.
- **ABS:** a física não calcula deslizamento por roda. O ABS entra quando o freio pedido (`FreioDiantG` × alavanca) passa de 92% da aderência (`GripMu` × superfície). É uma **estimativa** documentada.
- **Superfície:** raycast sob a moto a cada 0,12 s, classificado pelo nome do material ou objeto (`SomSuperficie.Classificar`). O mapa não tem tags de superfície; se o mapa ganhar um sistema de materiais, troque só essa função.
- **Corrente:** rotação da roda × dentes da coroa; a carga é acelerador × (1 − embreagem).
- **Sem som de vento:** removido a pedido do kx em 2026-12-10. `MotoFisica.ProtecaoVento` ficou sem uso.
- **Impactos:** `OnCollisionEnter` usa `impulse` (N·s). No máximo um impacto a cada 80 ms e 8 eventos na fila.

## Multiplayer

Não se transmite áudio, só parâmetros. O `MotoNet` já levava giro, acelerador, carga, freios, embreagem, corte, motor ligado, queda, chão, grau e estacionada. Cada cliente sintetiza localmente. Sobre a moto remota:

- **Doppler:** sai da velocidade radial ao ouvinte e entra no `EngineAudio.doppler`. O clipe 3D do Unity é constante, então o Doppler nativo não funcionaria.
- **Oclusão:** linecast a cada 0,2 s e passa-baixa de 1,4 kHz atrás de parede. A absorção do ar cresce com a distância.
- **LOD:** as N motos remotas mais próximas soam com tudo (Baixa 2, Média 4, Alta 8, Ultra 14). As outras perdem a camada de veículo; o motor pausa além de 280 m.
- **Chat de voz:** com 3 ou mais motos remotas a menos de 40 m, cada uma é atenuada por 1,6/√n (mínimo 0,45), para a voz continuar inteligível. O volume do chat vai para o `Vivox SetOutputDeviceVolume`.
- **Sem duplicação:** impactos da moto remota não são gerados localmente (a física é do dono). Só a queda, que é sincronizada.
- **Troca de moto ou escape:** `Configurar` / `ConfigurarEscape` publicam a configuração por referência ao callback. Ao destruir a moto, as fontes e os clipes são destruídos juntos.

## Como adicionar uma moto

1. Ficha em `MotoFisica` (giro, marchas, timbre, quickshifter, coroa).
2. Motor em `MotoSomPerfis.motores`: cilindros, cilindrada e **intervalos de ignição em graus** somando 720.
3. Compatibilidade de escapes em `Resources/Pecas/catalogo_rua.json`.
4. Acrescentar o índice e a pasta em `KxBancadaAudio.Motos/Pastas` e rodar o lote. O teste de identidade falha se a assinatura ficar igual à de outra moto.
5. Ficha técnica em `docs/audio/motos/`.

## Testes

```
Unity.exe -batchmode -projectPath <cópia QA> -executeMethod KxMotos.KxBancadaAudio.Lote -kxProjeto <projeto> -logFile <log>
```

O Unity fica aberto no projeto, então o lote roda na cópia de QA (`%TEMP%\KxMotos-Walk-QA-bd4195d0`, robocopy /MIR de Assets, ProjectSettings e Packages). Resultado de 2026-12-10: **174 de 174**; `KxTesteEfeitos`: **16 de 16**. Detalhes em `RELATORIO_TESTES_AUDIO.md`.

## Arquivos gerados

`ArtSources/Audio/Motorcycles/<Moto>/Motor/*.wav` (48 kHz/24 bit, 6 cenários), `<Moto>/Escapamentos/*.wav` (16 bit, um por escape compatível), `Surfaces/` (12 superfícies) e `Shared/` (eventos). Somam ~66 MB e ficam fora de `Assets`: o Unity não os importa e eles não entram no build. Não foram commitados: decidir se entram no git (são pesados) ou se ficam só locais.

## Licenças

Nenhum recurso externo de áudio foi usado. Todo som é gerado pelo código do projeto. Ferramentas: Unity (licença do projeto). Nenhuma biblioteca nova.

## Limites conhecidos (o que ainda precisa de validação)

1. **Escuta comparativa com as motos reais não foi feita.** O ambiente não reproduz nem analisa vídeos externos. A bancada prova cadência, headroom e diferença espectral, não fidelidade perceptiva. Primeiro par a ouvir: **XJ6F × Brutale** (distância 0,181, a menor). As duas são 4 em linha a 180°; a diferença hoje está só no timbre.
2. **Unity Profiler no aparelho (iPhone)** não foi rodado. O custo medido no editor é 1,7% de um núcleo por motor + 1,0% pela camada de veículo; 41% no pior caso de 15 motos com tudo ligado, antes do LOD.
3. **Marcha não vai pela rede.** O engate da moto remota não toca; o giro e o autoblip tocam.
4. **Ambiente:** não há reverberação por ambiente (túnel, beco, garagem). Existe só a oclusão e a absorção do ar das motos remotas. O canal "Ambiente" do menu está reservado.
5. **Garupa:** o garupa não tem perspectiva própria. Ele ouve como o piloto.
6. **Partida a frio, temperatura e partida malsucedida** não são simuladas pela física, então não têm som próprio.
7. Superfícies dependem do nome dos objetos do mapa. Hoje quase tudo cai em asfalto, terra (terreno) ou concreto.
8. O rascunho `SinteseMotor.cs` / `PerfilAcustico.cs` da tentativa anterior (guia de onda) existia só na cópia de QA e foi apagado pelo robocopy /MIR desta execução. Ele nunca foi integrado nem testado.
