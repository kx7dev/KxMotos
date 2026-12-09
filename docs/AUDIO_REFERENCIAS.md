# Áudio — referências e critérios de autoria

Pedido: recriar o caráter dos nove motores, com corpo grave e médio, identidade individual e diferenças audíveis entre escape original, abafado, esportivo e tubo aberto. A afinação precisa acompanhar o giro e a sequência de combustão; apenas reduzir o pitch ou aumentar o ganho não reproduz essas diferenças.

## Referências pesquisadas

- [Honda CRF1100L Africa Twin 23YM — ficha oficial](https://hondanews.eu/eu/en/motorcycles/media/pressreleases/408726/23ym-crf1100l-africa-twin): bicilíndrico paralelo 1084 cc com virabrequim de 270°. A síntese deve usar intervalos alternados 270°/450° por ciclo de quatro tempos, não os 180°/540° da CB500X.
- [Honda — tecnologia do motor Africa Twin](https://global.honda/en/tech/CRF1100L_Africa_Twin/engine/index.html): explica o caráter pulsante associado ao virabrequim de 270°.
- [Ducati Streetfighter V4 MY21 — brochure do fabricante](https://downloads.ctfassets.net/x7j9qwvpvr5s/1VZB1aLy0tDbLbFHURTgHm/5596d5850861dc1a55395d78344097bb/Brochure_MY21_Streetfighter_V4_ENG__.pdf): Desmosedici Stradale V4 a 90°, 1103 cc e Twin Pulse.
- [Ducati — sequência Twin Pulse](https://www.ducati.com/us/en/bikes/panigale/panigale-v4-2024/engine): posições de ignição 0°, 90°, 290° e 380°; intervalos 90°/200°/90°/340°. Usar essa arquitetura do Stradale, sem atribuir a ficha de potência MY24 à Streetfighter MY21.
- [MV Agusta — comunicado original da Brutale 1000 Serie Oro, 05/11/2018](https://cdn.abicart.com/shop/8037/art99/164138099-f1f545-05.11.2018_MV_Agusta_Brutale_1000_Serie_Oro_EN.pdf): quatro cilindros em linha, 998 cc; descreve desenvolvimento do motor e do escape.
- [Canal oficial MV Agusta](https://www.youtube.com/channel/UC3FX0YJznTI8eK6rwQaB2iw): há referência publicada de som de motor/escape da Brutale 1000 Serie Oro. Localizada para pesquisa; ainda não registrada uma comparação acústica ou escuta validada nesta execução.

Esses documentos sustentam arquitetura e cadência. Não constituem uma medição acústica dos timbres. As gravações externas não serão incorporadas ao projeto sem licença que permita esse uso; a síntese do jogo é autoral e deve ser descrita como tal. A comparação de sinal e a escuta das saídas geradas precisam permanecer separadas dos testes de estabilidade de software.

## Verificações necessárias

- Transições sem cliques artificiais: marcha acima/abaixo, aceleração livre com embreagem, carga contra freio, retomada, desligamento e troca de moto.
- Corte de ignição sincronizado ao motor, sem dobrar o corte pelo volume/acelerador ou acumular estouros atrasados.
- Identidade por motor e resposta por escape; tubo aberto não deve ser só volume mais alto ou um apito.
- Cadência correta por 720°, sinal finito, DC controlado, headroom, ausência de clipping e comparação em 44,1/48 kHz.
- Garantir configuração coerente no callback de áudio ao trocar motor e ao aplicar remap; os controles públicos atuais são escritos separadamente e merecem uma checagem de concorrência.
- Validar o callback real no player PC, além do render PCM offline; registrar o limite de validação em iPhone no ambiente Windows.
