# Reforma da oficina

Pedido: `PROMPT_REFORMA_OFICINA.md`. Andamento e estados: `../../REFORMA_OFICINA_PROGRESSO.md`.

## Como funciona

**Montagem.** Cada moto tem uma ficha `MotoParticao` em `Resources/Pecas/Particoes/moto_N`: quais triângulos formam cada peça, quais variantes existem, o que depende do quê e que apoio aparece quando algo sai. O jogo aplica a ficha por cima do perfil antigo, que continua no lugar.

- Uma peça some com tudo que é só dela: parafusos, lente, luz, colisor e ponto de raspagem.
- Dependência: se o suporte sai, quem está preso nele sai junto, e a oficina avisa antes de aplicar. Ao reinstalar, volta o que estava.
- Apoio: sem a frente, o painel ganha uma haste própria na mesa de direção e passa a virar com o guidão.

**Raspagem** (`MotoRaspagem`, `ScrapeFx`). A cada passo, os pontos mais baixos de pedaleira, traseira e bagageiro procuram o chão com uma consulta física. Só há faísca com contato, deslizamento, peça de metal e piso duro. Cada lado é independente.

**Desgaste** (`RabetaDesgastavel`). Cresce com a distância raspada e só onde encostou. Primeiro risca, depois gasta a tinta, depois come o material. É gravado por conjunto de peças: rabeta nova não herda desgaste. Repintar não conserta; restaurar e reparar são coisas separadas.

**Pintura** (`MotoPersonalizacao`, shader `KxMotos/MotoRealista`). Cor livre (paleta, HSV, HEX, RGB) por região ou peça, em 8 acabamentos: fosco, acetinado, brilhante, metálico, perolizado, anodizado, cromado e candy. Pintar não cria material nem textura: tudo vai por propriedades do renderer.

**Gravação e rede.** Formato 3, usado só quando há peça nova ou acabamento novo. Sem isso, grava nos formatos 1 e 2 de antes. Saves antigos são migrados: "rabeta compacta" e "frente compacta" viram original, placas curtas viram eliminador.

## Matriz por moto

Todas têm "Só o cano", sem paralama e sem painel. "—" quer dizer que a peça não existe no modelo.

| | XJ6F | CB500X | Twister 300 | S1000RR | Brutale | Africa Twin | Streetfighter V4 S |
|---|---|---|---|---|---|---|---|
| Sem frente | sim | sim | sim | sim | sim | sim | sim |
| Farol redondo (preso no garfo) | sim | sim | 4 frentes próprias | sim | sim | sim | sim |
| Bolha | — | sai com a frente | — | sai com a frente | — | sai com a frente | — |
| Retrovisores | só instalar (modelo não traz) | tirar, só um lado | tirar, só um lado, trocar | tirar, só um lado; saem com a frente | tirar, só um lado, trocar | tirar, só um lado, trocar | tirar, só um lado, trocar |
| Sem rabeta (lanterna de LED no chassi) | sim | sim | sim | sim, subchassi novo | sim | sim | sim |
| Placa: eliminador / sem suporte | sim | sim, e só a placa | sim, e só a placa | sim, e só a placa | — | sim | — |
| Setas dianteiras | sim | sim | sim | no retrovisor | sim | sim | sim |
| Setas traseiras | sim | sim | sim | sim | — | sim | — |
| Carenagem lateral ou aletas | sim | sim, sai com a frente | sim | sim, e sem asas | — | protetor | asas |
| Bagagem | — | bolsa | — | — | — | laterais, topo, só suportes, nada | — |

## Refazer ou acrescentar peças

1. Na cópia de testes: `bash rodar.sh KxTesteReforma.Batch exp -kxModo exportar`.
2. Regras em `Tools/Oficina/Reforma`: `motos.py` (o que é cada peça), `pecas.py` (peças modeladas), `opcoes.py` (variantes, dependências, posições).
3. `python testar.py` procura peça solta em todas as combinações; `python buscar_farol.py` acha a posição do farol com mais folga.
4. `python gerar.py`, copiar `ArtSources/Oficina/Reforma` para a cópia e rodar `-kxModo importar`.
5. Conferir no jogo: `soltas`, `esterco`, `fotos`.

Modos da bancada: inventario, fotos, soltas, esterco, vistas, raspagem, fotosraspagem, garupa, fps, sala, pintura, galeria, salvar, hud.

## O que foi medido

Tudo no editor, em batchmode, na cópia de QA. Nada aqui foi medido em celular nem em sala online de verdade. Saídas em `evidencias/depois/*.txt`.

| Teste | Resultado |
|---|---|
| Peças soltas, todas as variantes, 7 motos | 73 casos antes, 0 depois |
| Guidão de batente a batente com farol redondo | nenhum contato novo; menor folga 6 mm (S1000RR, haste do painel) |
| Ponto da faísca até o contato | até 12 mm |
| Sem contato, no ar, parada, grau alto sem encostar, terra, grama, areia, plástico | 0 faíscas |
| Desgaste a 30, 60, 90, 120 Hz e variável | diferença de até 2,5% |
| Com e sem garupa | iguais: o controlador não tem massa de garupa, então não há diferença física a refletir |
| 24 prévias canceladas e 8 trocas de moto | materiais e objetos não crescem |
| Cópia remota pelo mesmo pacote da sala, pacote corrompido, save antigo | 0 falhas |
| 15 motos à vista | 42,3 ms antes, 45,2 ms depois (+7%); chamadas 9096 → 10678, trocas de passe 951 → 917 |
| 1 moto | 10,35 ms antes, 10,75 ms depois |
| Raspagem com 13 de 15 motos raspando | sem custo mensurável |

## Falhas que já existiam

- `KxTesteRua`: pacote antigo de rede não preserva o tipo de estalo.
- `KxTestePainelOLED`: S1000RR só mostra uma marcha no roteiro do teste.
- `KxTesteMontar`: 7 a 9 contatos ao subir e descer, variando de rodada para rodada, iguais na versão antiga.
- Build de Windows: termina com sucesso, mas registra 35 erros sem texto no log. A versão antiga registra os mesmos 35. O jogo compilado não foi aberto (usaria os saves reais).

## Limites conhecidos

- Baú lateral da Africa Twin encosta no chão a cerca de 44° e a moto deita até 50,8°: no limite, entra cerca de 9 cm no asfalto. Já era assim. Corrigir muda a pilotagem.
- S1000RR: a pedaleira só tocaria a uns 60° e o jogo limita a 55°. Não há faísca de pedaleira em curva nela.
- XJ6F: o modelo não traz retrovisores de fábrica; dá para instalar.
