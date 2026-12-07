# Fichas ergonômicas do piloto (MotocaLoko)

Revisão de 2026-12-07. Vale para o rig MotocaLoko (`rigPG2`) nas 9 motos (tipoModelo 0–8).

## O que estava errado

- O quadril era posto com recuos fixos (`EncaixePilotoMotocaLoko().y`: XJ6F −8,5 cm, Twister −9,8 cm,
  Brutale −8,3 cm, CB500X −5,5 cm, CG −4,0 cm). Medido no ensaio `KxPosturaFinal` (estado parado), o centro do
  contato dos glúteos ficava 16–24 cm atrás da borda dianteira do banco. Na XJ6F (−6,1 cm) e na Twister (−2,7 cm)
  ele já estava na subida do banco do garupa.
- O tronco saía do alcance até as manoplas: 25–39° em todas as motos, inclusive nas trail (CB500X 26,7°,
  Africa Twin 24,7°). Não havia categoria de moto.
- Com a bacia atrás, a perna ia quase esticada até a pedaleira e os braços ficavam esticados sem alcançar a
  manopla (pulso a 20–108 mm do alvo).

## O que mudou

| Arquivo | Mudança |
|---|---|
| `Scripts/ErgonomiaFichas.cs` (novo) | Ficha por moto (categoria, tronco alvo/faixa/tuck, recuo dos glúteos, inclinação da pelve, faixa do cotovelo e da coxa, dedos na embreagem, plataforma, Knee Hint lateral). Lê do `BancosMedidos` a borda dianteira do banco, o bolso e o início da rampa do garupa e calcula o Seat Anchor. |
| `Scripts/MotoErgonomia.cs` | Guarda a ficha e cria o Seat Anchor (`Ficha · assento do piloto`, filho do chassi), recalculado em `AtualizarPecas` a cada troca de peça. Um `ContatoErgonomico` de quadril vindo de peça instalada tem prioridade. |
| `Scripts/Rider.cs` | `HipPoint` usa o avanço medido (`encaixeLongitudinal`) no lugar do recuo fixo. O tronco vem da ficha, medido (quadril → base do pescoço) e corrigido; o alcance da manopla passa pelos ombros (clavículas) antes de inclinar mais, até +15° além da faixa só se a mão não alcançar. A pelve usa a inclinação da ficha. |
| `Scripts/RiderErgonomia.cs` | `CentroGluteos` (centro do apoio das amostras dos glúteos), `AncorarGluteos` (leva o glúteo ao Seat Anchor com os pés presos e integra o avanço no `HipPoint`; parte dinâmica −6/+5 cm), `BasculaPelveNoBanco` (desce o corpo refazendo as pernas e, se a coxa segurar, retroverte a pelve até 15°), compressão da face interna da coxa de 8 mm, Knee Hint da ficha no `PoloJoelhoNoTanque`, ferramentas de editor para o ensaio. |
| `Editor/KxPosturaFinal.cs` (novo) | Ensaio das 9 motos × 11 estados com medidas (CSV) e fotos da câmera do jogo. |
| `Tools/Anatomia/postura_resumo.py` (novo) | `resumo.csv` antes × depois e folhas de contato por moto. |

## Reproduzir

```powershell
Unity.exe -batchmode -projectPath <copia_QA> -executeMethod KxMotos.EditorTools.KxPosturaFinal.Batch -kxSaida <pasta> -logFile <log>
python Tools/Anatomia/postura_resumo.py <pasta_antes> <pasta_depois> <pasta_saida>
```

Sem `-nographics` (as fotos usam a câmera do jogo). `-kxSemFotos` mede sem fotografar, `-kxMotoPostura 0,5,8`
escolhe motos, `-kxEstadosPostura parado,grau` escolhe estados e `-kxFicha "5:recuoGluteos=0.16;troncoAlvo=40"`
muda a ficha só no ensaio (calibração).

## Resultado medido (estado parado, antes → depois)

Glúteo atrás da borda do banco (cm) / à frente da rampa do garupa (cm) / tronco (°) / coxa E (°):

| Moto | Glúteo × borda | Glúteo × rampa | Tronco | Coxa |
|---|---|---|---|---|
| XJ6F | 24,1 → 15,0 | −6,1 → +3,0 | 39 → 30 | 34 → 42 |
| CG 125 | 16,0 → 14,9 | 26 → 27 | 33 → 13 | 54 → 53 |
| PCX | 20,4 → 13,0 | 4,8 → 12,2 | 31 → 4 | 60 → 48 |
| CB500X | 18,4 → 19,0 | 6,8 → 6,2 | 27 → 19 | 38 → 39 |
| Twister | 23,1 → 17,0 | −2,7 → +3,4 | 33 → 21 | 31 → 38 |
| S1000 RR | 21,2 → 16,0 | 2,8 → 8,0 | 39 → 47 | 27 → 34 |
| Brutale | 11,6 → 16,5 | 13,6 → 8,7 | 29 → 36 | 37 → 38 |
| Africa Twin | 20,5 → 19,6 | 7,1 → 8,0 | 25 → 20 | 39 → 42 |
| Streetfighter | 13,3 → 16,0 | 7,1 → 4,4 | 29 → 36 | 45 → 42 |

O glúteo fica à frente da rampa do garupa nos 11 estados das 9 motos (resíduo do assento ≤ 0,5 mm).

## Pendências conhecidas

- O tronco passa da faixa da categoria (até +15°) quando a mão não alcança a manopla. O braço do MotocaLoko
  (0,479 m ombro–pulso) é curto para as manoplas de XJ6F, Brutale, Streetfighter, CB500X e Africa Twin.
- Os glúteos ficam 9–21 mm acima do banco: quem apoia é a face interna das coxas. Comprimir 20 mm resolve parte,
  mas a coxa passa a entrar no banco (testado e revertido).
- Coxa acima de 40° na CG 125 e na PCX (pedaleira/plataforma quase embaixo do quadril). Na PCX o piloto ainda
  parece em pé e as pernas atravessam a carenagem.
- Mãos a 6–8 cm da manopla no esterço total da Brutale, Africa Twin e Streetfighter.

## Rodada 2 (2026-12-07)

- Proporções medidas no rig escalado (pose de descanso): estatura 1,759 m, ombro→pulso 0,479 m (braço 0,269 +
  antebraço 0,211), coxa 0,351 m, canela 0,373 m, altura do ombro 1,394 m, do quadril 0,825 m. A escala está certa;
  braços e pernas são curtos para a estatura em proporção parecida (o tronco e a cabeça é que são longos).
  Os ossos não foram deformados.
- Faixas de tronco ajustadas a este rig (S1000 RR 40–48°, Brutale/Streetfighter 25–33°, XJ6F 22–30°, Twister/CG
  12–20°, CB500X/Africa 8–16°, PCX 0–8°). O glúteo vai 2–4,5 cm mais à frente. As clavículas avançam antes de o
  tronco inclinar além da ficha.
- Assento: quando a face interna da coxa apoia antes, as coxas abrem no quadril (joelho até 2,5 cm para fora)
  antes de a pelve bascular. A coxa pode comprimir até 14 mm.
- Joelho esquerdo com correção própria (o polo gira mais à frente desse lado).
- Esterço total: a coluna gira até 24° para o lado da manopla mais longe e a clavícula desse lado avança.
- Ensaio: novo estado `manetes` (freio + embreagem) e closes das mãos e dos pés em frenagem, aceleração e manetes.
