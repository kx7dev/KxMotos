# Escapamentos: modelos, calor, estouros, chamas e oficina

Feito em 10/12/2026. Vale para as 7 motos do jogo. CG 125 e PCX estão desativadas: têm ficha, mas não foram refeitas nem testadas.

## Como funciona

1. **Calor** (`EscapeTermica`): 11 regiões do cano trocam calor com o gás, o ar e entre si. Entram giro, acelerador, corte, velocidade, vento e temperatura do dia.
2. **Estouro** (`EscapeCombustao`): mistura não queimada chega ao escape (corte, fechar a mão, redução, mapa de pops), o catalisador consome uma parte e o resto só acende com parede quente e ar. O instante é sorteado conforme o estado, nunca em ritmo fixo. Tudo aqui é *afterfire*; não existe *backfire* no sistema.
3. **Um evento move tudo**: som, chama, luz, fuligem e calor saem do mesmo `EventoEscape`, no mesmo quadro.
4. **Chama** (`EscapeChamas` + `KxEscapeChama.shader`): volume percorrido ponto a ponto, preso à boca real e levado pelo vento relativo. Cada saída tem a sua.
5. **Metal quente** (`KxEscapeCalor.shader`): brilho de corpo negro pela temperatura de cada ponto. A mancha azul ou dourada é outra camada (óxido) e não emite luz.
6. **Rede**: 4 bytes por evento e 4 bytes de temperatura. A cor e o perfil vão na configuração da moto. Valores fora do limite são cortados ao ler.

A cor da chama é só aparência: não entra em calor, potência nem som.

## Peças

| Moto | Original | Opções da oficina |
|---|---|---|
| Todas | | só o cano, próprio de cada moto |
| XJ6F | refeito | 4x1 em inox · curto em carbono |
| S1000RR | refeito | titânio · curto em carbono |
| Africa Twin | refeito, 2 saídas | titânio · curto em inox |
| Ducati V4 S | saídas abertas | dupla alta 4-2-1-2 · curtos sob o motor (os dois completos por baixo) |
| Brutale 1000 | malha que já existia | 4 saídas em titânio · dupla em carbono (refeitas a partir da junção real) |
| CB500X | malha que já existia | 7 ponteiras de rua refeitas |
| Twister 300 | malha que já existia | 11 ponteiras de rua refeitas |

Todas têm parede, miolo, soldas, cintas, parafusos e suporte, em 3 níveis de detalhe. Folga mínima da roda com 100 mm de curso: 15 mm (S1000RR com sistema em titânio).

## "Só o cano"

Substitui a antiga opção "sem escapamento" (o id gravado continua `nenhuma`, para não perder saves nem quebrar a rede). Cada moto tem modelo, ficha de calor e ronco próprios. O "Somente cano" genérico da CB500X e da Twister foi unificado aqui.

| Moto | Como é feito | Boca |
|---|---|---|
| XJ6F | 4x1 direto, curto, do lado direito | 48 mm |
| CB500X | coletor de fábrica e um toco na junção; o catalisador fica | 45 mm |
| Twister 300 | toco depois da câmara do catalisador | 38 mm |
| S1000RR | coletor sem catalisador até o encaixe de 60 mm | 57 mm |
| Brutale | as 4 bocas do 4x1x4 sem as capas | 40 mm |
| Africa Twin | coletor 2x1 cortado na junção | 49 mm |
| Ducati V4 | um cano por banco de cilindros, com tubo de equalização | 51 mm |

Referência: vídeos brasileiros de motos assim ([XJ6](https://www.youtube.com/watch?v=F06T7Ml1sOg), [S1000RR](https://www.youtube.com/watch?v=xz-Grt-PqEg), [Twister 300](https://www.youtube.com/watch?v=Kw6xZK9AIYM), [CB500X](https://www.youtube.com/watch?v=hN5g9btR2wg), [Africa Twin](https://www.youtube.com/watch?v=J_qJT16FBuM)). O que se vê: cano curto, atrás da pedaleira do piloto e antes da roda, corte simples, boca escura. Encaixe de 60 mm da S1000RR: [link pipe 2019-2025](https://www.ebay.com/itm/357771937726). Para a Brutale 1000 e a Streetfighter V4 não achei nenhum exemplo real só com o cano: essas duas seguem a junção real do modelo e a construção dos sistemas sem catalisador à venda ([SC-Project](https://shop.sc-project.com/en/brands/ducati/streetfighter-v4-2020/d33a-lt41t-s1-titanium-exhaust-with-de-cat-link-pipe), [QD](https://motorcycleperformancestore.co.uk/products/qd-black-underseat-decat-exhaust-system-ducati-streetfighter-v4-s-2021-24)). Os diâmetros das bocas, fora o da S1000RR, são estimativa.

**Ronco** (`EngineAudio`, bloco "Sem silencioso"): o pulso de cada explosão corre um tubo com o comprimento daquela moto, uma parte volta invertida da boca, e a frente de pressão empina com carga e giro. A V4 e a Brutale têm dois tubos com tempos diferentes. Não é gravação: é síntese, ajustada por medida, sem comparação de ouvido com a moto real. Prévias em `ArtSources/Audio/Motorcycles/*/SoOCano`.

## Junções reais da Ducati e da Brutale

Todo sistema novo tem de sair destes pontos (espaço do LeanPivot, metros):

- Ducati, banco dianteiro: (-0,054; 0,206; 0,082), virado para trás. Banco traseiro: (0,084; 0,383; -0,273), virado para baixo.
- Brutale: (0,114; 0,458; -0,278), atrás da chapa perfurada do lado direito.

`Tools/Escape/folga.py` mede a distância de um tubo até cada peça da moto e acha caminho livre entre dois pontos.

## O que é medido e o que é estimado

- **Medido no jogo:** trajeto dos tubos, posição e direção das bocas, folgas.
- **Das fichas de cada moto** (`docs/audio/motos/*.md`): cilindrada, número de cilindros, arranjo dos coletores quando documentado.
- **Estimado:** espessura das paredes, massa, volume interno, exposição ao vento, quantidade de mistura por situação, queda de calor no silencioso.
- **Não confirmado em fonte:** layout 4x2x1x2 da Ducati, posição do catalisador da Brutale, número de saídas do silencioso de fábrica da S1000RR K67.
- As opções da oficina são peças autorais. Não copiam produto nem marca real.

## Moto ou escape novo

1. Ficha em `EscapeFichas.Base()` e trajeto em `EscapeFichas.Trajeto()`.
2. Modelo em `Tools/Escape/modelos.py`, gerado com `gerar.py`; ponteira de rua em `rua.py`. Saída em `ArtSources/Escape/modelos` e `ArtSources/Escape/rua`.
3. Menu **KxMotos > Escapamento > Importar modelos**.
4. Nome do material não pode ter "escap", "ponteira" nem "exhaust": essas palavras ligam o cromado automático.

## Diagnóstico e testes (só no editor)

- **KxMotos > Escapamento > Diagnóstico ao vivo**: calor por região, mistura, eventos, emissores e custo, com o jogo em Play.
- `KxTesteEscape.Batch -kxModo pecas|chama|calor|fisica|oficina|rodar|sala`, sempre em cópia de testes.
- `KxTesteEfeitos.Batch`: regras dos estouros, som e pacotes de rede.

## Limites conhecidos

- O jogo não tem chuva. O vapor de chuva no metal quente está pronto, mas `EscapeAmbiente.Chuva` fica em 0.
- No celular a tela não é copiada, então o ar quente usa ondas sem refração.

## Fontes

- [Cores do óxido no inox 304](https://tubingchina.com/Heat-tint-temper-colours-on-stainless-steel-surfaces-heated-in-air.htm)
- [Cores do óxido no titânio](https://finishing.com/393/54.shtml)
- [Faixas de incandescência](https://en.wikipedia.org/wiki/Red_heat)
- [Backfire e afterfire](https://en.wikipedia.org/wiki/Back-fire)

## Resultado dos testes (10/12/2026)

| Teste | Resultado |
|---|---|
| 7 motos × todos os escapes: calor, estouros, cada saída, materiais | sem falha (`fisica.txt`) |
| Moto ligada de verdade, 9 ciclos de corte e alívio em cada uma | fria não estoura; pops só com o conjunto quente (`rodar.txt`) |
| Oficina: prévia, salvar, restaurar, mapa de pops | 7 de 7 (`oficina.txt`) |
| Sala com 15 motos no editor | +0,7 a +1,8 ms por quadro conforme o nível, com todas estourando (`sala.txt`) |
| Regras, som e pacotes de rede (`KxTesteEfeitos`) | 17 de 17 |
| Bancada de áudio | 173 de 173 |
| Ergonomia, oficina, iluminação, freio, shaders realistas | passaram |
| Compilação para Windows | gerou o jogo (3,3 GB); o relatório da Unity contou 35 erros sem mensagem no registro |

Ainda não testado: iPhone real, partida online entre computadores diferentes e o executável em uso.

Falhas fora deste trabalho: `KxTesteOficinaPosto` espera um mapa antigo, e `KxTesteMontar` acusa mãos e pés encostando na moto ao subir e descer.

Versão anterior dos arquivos trocados: `ArtSources/Escape/backup_antes_20261210`. Fotos: `docs/escape/fotos`.
