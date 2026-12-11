# Ducati Streetfighter V4 S: ficha para síntese de som

Registro de 2026-12-10. Marcação: **C** = confirmado na fonte do fabricante já citada em `docs/AUDIO_REFERENCIAS.md`; **M** = dado conhecido do modelo, mas **não reconferido numa fonte nesta execução** (conferir antes de publicar); **J** = calibração do jogo.

## Identificação da versão

- Alvo: Streetfighter V4 S de primeira geração (MY2020–2022), motor Desmosedici Stradale 1103 cm³. A arquitetura vem do brochure MY21 da Ducati (**C**). O modelo 3D não traz o ano-modelo no nome dos arquivos, então a geração foi deduzida pela carroceria: asas biplano e farol em "V" da primeira geração. Isso **não foi conferido** contra a MY2023+.

## Mecânica que define o som

| Item | Valor | Status |
|---|---|---|
| Motor | V4 a 90°, Desmosedici Stradale, 1103 cm³ | C |
| Virabrequim | contra-rotante, moentes a 70° ("Twin Pulse") | C (arquitetura) |
| Posições de ignição | 0°, 90°, 290°, 380° no ciclo de 720° → intervalos 90/200/90/340 | C ([Ducati, Twin Pulse](https://www.ducati.com/us/en/bikes/panigale/panigale-v4-2024/engine)) |
| Diâmetro × curso | 81 × 53,5 mm | M |
| Compressão | 14,0:1 | M |
| Potência / torque | ~153 kW a 12.750 rpm · ~123 Nm a 11.500 rpm | M |
| Corte de giro | 14.500 rpm (ficha do jogo, `MotoFisica.Streetfighter`) | M |
| Marcha lenta | 1.350 rpm | J |
| Câmbio | 6 marchas, Ducati Quick Shift up/down (DQS EVO 2) | M |
| Embreagem | multidisco em banho de óleo, deslizante, comando hidráulico | M |
| Escape original | 4-2-1-2 com dois silenciosos curtos sob o motor | M |

## O que torna o som reconhecível, e como o sintetizador modela isso

- **Cadência irregular Twin Pulse.** Duas explosões próximas (90°), pausa (200°), mais duas próximas (90°) e uma pausa longa (340°). Isso dá o "rosnado" de V-twin grande, apesar dos 4 cilindros. Em `MotoSomPerfis` ela está como `intervalos = {90, 200, 90, 340}`. A bancada mede a ordem dominante 1,0 e o peso da ordem 2 em 0,06: o espectro **não** se parece com o de um 4 em linha (ordem 2 = 0,79–0,88 em XJ6F, S1000RR e Brutale).
- **Bancadas desiguais.** O coletor do V une as bancadas dianteira e traseira com comprimentos diferentes. Isso entra no `CilAmp = {1, .96, 1, .94}` e no `ColetorSeg = 4,2 ms` (**J**).
- **Quickshifter e autoblip.** `MotoFisica.Quickshifter = Autoblip = true`. Na troca para cima sem embreagem, o corte de ignição dura 55 ms (física). Na redução, a acelerada automática fica em ~0,1 s com carga de 0,8 no som (`MotoController.AtualizarEstadoAudio`), e a física casa o giro.

## Pendências

- Conferir os itens **M** no manual do proprietário MY2020–2022.
- Comparar por escuta os renders `ArtSources/Audio/Motorcycles/Ducati_StreetfighterV4S/` com gravações de referência. Esta execução não tinha como reproduzir nem analisar vídeos externos, então nenhuma escuta comparativa foi feita.
