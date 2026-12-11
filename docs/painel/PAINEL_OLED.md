# Painel OLED das motos

Reformulação de 2026-12-10: os painéis das 7 motos ativas viraram displays OLED desenhados por shader, ocupando a
face frontal inteira da carcaça (sem moldura), com dados reais da física.

## Como funciona

| Peça | Arquivo | Papel |
|---|---|---|
| Malha de cada tela | `Assets/KxMotos/Resources/PainelOLED/tela_MM_K.asset` + `telas_medidas.json` | Face frontal da carcaça, medida no próprio modelo; UV em milímetros (origem no centro, x para a direita do piloto) |
| Medição / geração | `Editor/KxPainelOLEDMedir.cs` | Raio da câmera de 1ª pessoa → plano da tela → **união de todas as superfícies coplanares** (tela, moldura impressa, face preta, espias) num mapa de 0,25 mm → contorno → placa única 0,6 mm à frente |
| Remodelagem S1000 RR | `KxPainelOLEDMedir` com `-kxAchatar` | O bisel octogonal (facetas a 12°/27°) foi achatado no plano da tela direto em `PG2Veiculos/Arte/Mesh/Chassi sem lateral e asinhas_semTampa.asset`; original em `ArtSources/PainelOLED/backup/` |
| Shader | `Art/Paineis/OLED/Shader/KxPainelOLED.shader` | Preto absoluto + vidro antirreflexo (PBR da URP: sol, postes, farol, sondas de reflexo) + interface como emissão; uma variante por tela (`KXO_*`) |
| Biblioteca | `KxOLEDLib.hlsl` | Primitivas SDF, arcos segmentados, texto e números do atlas SDF, ícones, espias ISO desenhadas; anti-serrilhado pela derivada de tela |
| Layouts | `ArtSources/PainelOLED/telas/*.hlsl` → `python -I ArtSources/PainelOLED/gerar_telas.py` → `KxOLEDTelas.hlsl` | Uma função por tela. `S("TEXTO")` vira constante empacotada |
| Fonte | `ArtSources/PainelOLED/gerar_fonte.py` → `kx_oled_fonte.png` + `KxOLEDFonte.hlsl` | Atlas SDF 2048×1024 (Rajdhani Bold/SemiBold — OFL; Material Icons — Apache 2.0), R8 sem compressão |
| Jogo | `Scripts/KxPainelOLED.cs` | Cria as telas em cada moto (KxVisualRuntime), envia os dados só quando visível |
| Eletrônica | `Scripts/KxMotoEletronica.cs` | Setas, farol alto, modos, temperatura, hodômetro, trip, consumo, autonomia, bateria, inclinação máx. |
| Sinais da física | `Scripts/MotoSinaisPainel.cs` | Corte de injeção, ABS atuando, razão de tração; ganchos `ModoPotencia`, `ModoResposta`, `TcFator` |

## Comandos

PC: **vírgula / ponto** = seta esquerda / direita (as duas = alerta; apertar de novo desliga; cancelam sozinhas
depois da curva ou de 300 m em reta), **L** = farol alto, **B** = modo de pilotagem (só com o acelerador fechado).
iPhone: botões ◀ ▶, ALTO e MODO no velocímetro do HUD.

## Dados reais por elemento

- Velocidade (8 Hz, km/h), giro suavizado, marcha (N/R/D/número), corte de giro (`CorteInjecao`) e shift light
  (pisca 2 → 4 → 8 Hz a 1000/500/0 rpm antes de corte − 500).
- Combustível = `Tanque.Fracao`; consumo médio e autonomia = litros realmente consumidos (`ConsumoLitrosHora`) ÷ km
  rodados desde a ignição ("--.-" / "---" até ter dado).
- Temperatura: modelo térmico (carga × ventilação pela velocidade, termostato ~88 °C, ventoinha a 100 °C, esfria
  desligado). BMW: a faixa vermelha começa mais cedo com o motor frio (como no manual).
- ABS: acende no autoteste e até 5 km/h; depois só quando o ABS / anti-levantamento alivia o freio dianteiro.
- Controle de tração: acende quando a força pedida passa de 94 % do que o pneu aguenta (o corte é feito pela física).
- Modos: mudam de verdade resposta do acelerador, torque e o limite de tração. O modo padrão de cada moto mantém o
  comportamento original (BMW DYNAMIC, Brutale SPORT, Africa TOUR, Ducati SPORT). XJ6F, CB500X e Twister não têm
  modos (como as motos reais).
- Hodômetro salvo por moto (`kx_odo_N`), trip desde que o jogo abriu, relógio = hora do ciclo dia/noite.
- Ignição: ao ligar, nome da moto → autoteste (todas as espias + varredura do giro) → elementos entram em
  sequência; ao desligar (queda, tanque vazio, posto) o painel apaga suave até o preto.
- Brilho: dia 1,3 → noite 0,42 pela posição do sol (`KxCicloDia.Noite`), abaixo do limiar do bloom.

## Testes

- Prévia sem o jogo: `-executeMethod KxMotos.EditorTools.KxPainelOLEDPrevia.Lote` → `Logs/Visual/painel_oled/previa/`.
- Jogo rodando: `-executeMethod KxMotos.EditorTools.KxTestePainelOLED.Batch` → `Logs/Visual/painel_oled/teste/`.
- Compilação Metal (iOS) e D3D: `KxValidarShaderRealista.Batch` (inclui as 9 variantes do painel).
- Sempre numa cópia de QA (PlayerPrefs são divididos com o projeto; as ferramentas guardam e devolvem).

## Painel duplicado da Ducati (corrigido em 10/12/2026)

Brutale e Ducati trazem o painel em malha com ossos: o nó fica parado e quem vira é o osso. A tela nova estava presa no nó, então com o guidão virado a antiga aparecia atravessada. Agora `KxPainelOLED.OssoDoPainel` prende a tela no osso que move a carcaça, e os mostradores antigos das duas motos ficam desligados.
