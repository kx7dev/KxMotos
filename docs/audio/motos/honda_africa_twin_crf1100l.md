# Honda CRF1100L Africa Twin (2023, manual de 6 marchas): referência para síntese de som

Pesquisa feita em 2026-12-10. Nenhum áudio ou vídeo foi baixado nem ouvido.

Como ler a coluna de estado:
- **Confirmado**: número publicado por fonte identificada. "(trecho)" = lido só no resumo do resultado de busca, porque a página recusou a leitura direta.
- **Estimativa**: inferência minha, com a conta ao lado.
- **Não encontrado**: procurado sem sucesso. Não preencher com palpite sem marcar como tal.

## Identificação da versão

- Modelo: CRF1100L Africa Twin, ano 2023 (23YM), câmbio manual (MT). A DCT existe e tem relações e ruído próprios; não usar os números dela.
- Geração 2020-2023. A Honda declara que o 23YM só mudou de cor, sem mudança técnica [F1][F2]. Fontes 2020-2022 valem, portanto, para esta moto.
- **Não misturar com a 2024+**: compressão 10,5:1, torque 112 Nm a 5.500 rpm, dutos de admissão de 29 para 35 mm, silencioso redesenhado e som mais grave em alta [F3].
- Ruído homologado difere entre a versão standard e a Adventure Sports; aqui vale a standard.

## Ficha mecânica

| Item | Valor | Fonte | Estado |
|---|---|---|---|
| Arquitetura | 2 cilindros paralelos, líquido, 4T, SOHC Unicam, 8 válvulas (4/cil.) | F2, F4 | Confirmado |
| Cilindrada | 1.084 cm³ (1.083 teórico); ~541,8 cm³ por cilindro | F2, F5 | Confirmado; por cilindro = π/4 x 9,2² x 8,15 |
| Diâmetro x curso | 92,0 x 81,5 mm | F2, F5 | Confirmado |
| Compressão | 10,1:1 (2023) | F1, F2 | Confirmado. 10,5:1 é 2024+ |
| Levantamento de válvula | admissão 10,1 mm; escape 9,3 mm | F4, F6 | Confirmado |
| Diâmetro das válvulas, duração do comando | não encontrado | - | - |
| Unicam | um comando no cabeçote, derivado da CRF450R | F4 | Confirmado |
| Velas | 2 por cilindro, com ignição defasada entre elas | F5 | Confirmado |
| Virabrequim | 270° | F2, F4, F5 | Confirmado |
| Intervalos de ignição em 720° | 270° / 450° | conta | Estimativa (derivação geométrica): 720 - 270 = 450. A Honda só confirma 270° e "intervalo desigual" [F4] |
| Balanceiros | 2 eixos, que também acionam as bombas de água e óleo; sem engrenagens tipo tesoura | F4, F5 | Confirmado |
| Injeção | PGM-FI, acelerador eletrônico, corpos de 46 mm | F4, F7 | Confirmado |
| Potência máxima | 75 kW a 7.500 rpm | F1, F2, F5 | Confirmado |
| Torque máximo | 105 Nm a 6.250 rpm | F1, F2, F5 | Confirmado |
| Na roda (Adventure Sports ES) | 92 hp a 7.600 rpm; 69,5 lb-ft (94,2 Nm) a 6.300 rpm | F8 | Confirmado (trecho) |
| Na roda, dono, 2020 manual | 96,1 hp a 6.692 rpm; 77,9 lb-ft a 5.939 rpm | F9 | Trecho; corrida única, baixa confiança |
| Marcha lenta | 1.250 ± 100 rpm | F10 | Confirmado no manual oficial, mas a página traz 10,5:1, ou seja, é da série 2024+. Aplicação à 2023 = estimativa |
| Faixa vermelha | 8.000 rpm | F8 | Confirmado (trecho) |
| Limitador | não encontrado para a CRF1100L | - | Ver "Limitador" |
| Relação primária | 1,717 | F10, F11 | Confirmado |
| Dentes da primária | não encontrado | - | 79/46, 91/53 e 103/60 dão todos 1,717; não dá para deduzir |
| 1ª / 2ª / 3ª | 2,866 / 1,888 / 1,480 | F10, F11 | Confirmado |
| 4ª / 5ª / 6ª | 1,230 / 1,064 / 0,972 | F10, F11 | Confirmado |
| Final | 2,625 (16 / 42 dentes), corrente 525 | F10, F11 | Relação confirmada para 2022; dentes lidos no manual 2024+, coerentes: 42/16 = 2,625 |
| Embreagem | multidisco banhada a óleo, molas helicoidais, cames assistidos e deslizantes | F1, F2, F4 | Confirmado |
| Quickshifter | opcional, só na manual | F1, F2 | Confirmado |

### Curva de torque e potência (virabrequim)

Lida por mim, pixel a pixel, no gráfico Fig. 15 do artigo da Honda R&D [F5]. O gráfico vai de 3.500 a 8.000 rpm. Precisão de leitura: cerca de ±1 Nm (o pico sai 104,3 contra 105 oficiais).

| rpm | Torque (Nm) | Potência lida (kW) |
|---|---|---|
| 3.500 | 92,5 | 34 |
| 4.000 | 95,4 | 40,1 |
| 4.500 | 98,3 | 46,4 |
| 5.000 | 101,8 | 53,5 |
| 5.500 | 103,2 | 59,5 |
| 6.000 | 103,9 | 65,4 |
| 6.250 | 104,3 (oficial 105) | 68,3 |
| 6.500 | 103,2 | 70,2 |
| 7.000 | 99,7 | 72,8 |
| 7.500 | 95,5 | 75,0 |
| 8.000 | 88 | 73,6 |

Abaixo de 3.500 rpm: não encontrado.

## Acústica esperada

Tudo nesta seção é **estimativa por cálculo** a partir de 270/450 e das rotações da ficha.

- Frequência do ciclo: `f_ciclo = rpm / 120` (o padrão de dois pulsos se repete a cada 720°).
- Frequência média de ignição: `f_ign = rpm / 60` (2 explosões por ciclo).
- Intervalos: `t270 = 45 / rpm` s e `t450 = 75 / rpm` s.

| Ponto | rpm | f_ciclo (Hz) | f_ign média (Hz) | t270 (ms) | t450 (ms) |
|---|---|---|---|---|---|
| Marcha lenta | 1.250 | 10,42 | 20,83 | 36,00 | 60,00 |
| Média | 4.000 | 33,33 | 66,67 | 11,25 | 18,75 |
| Pico de torque | 6.250 | 52,08 | 104,17 | 7,20 | 12,00 |
| Pico de potência | 7.500 | 62,50 | 125,00 | 6,00 | 10,00 |
| Faixa vermelha (limitador exato desconhecido) | 8.000 | 66,67 | 133,33 | 5,63 | 9,38 |

### Ordens dominantes

Para dois pulsos iguais separados de 270°, o harmônico `n` do ciclo (ordem de virabrequim `n/2`) tem peso `2 x |cos(n x π x 270/720)|`. O máximo possível é 2. Para 180° troca-se 270 por 180.

| n | Ordem | Peso a 270° (Africa Twin) | Peso a 180° (CB500X) |
|---|---|---|---|
| 1 | 0,5 | 0,77 | 1,41 |
| 2 | 1 | 1,41 | 0 |
| 3 | 1,5 | 1,85 | 1,41 |
| 4 | 2 | 0 | 2,00 |
| 5 | 2,5 | 1,85 | 1,41 |
| 6 | 3 | 1,41 | 0 |
| 7 | 3,5 | 0,77 | 1,41 |
| 8 | 4 | 2,00 | 2,00 |

- Na Africa Twin dominam as ordens **1,5 e 2,5**, com 1 e 3 logo abaixo; a **ordem 2 se anula** e a 4 soma em fase.
- Os pesos valem depois do ponto de junção e com cilindros idênticos. O espectro final é este peso multiplicado pelo espectro do pulso de um cilindro e pela resposta do escape. Primários desiguais e variação de ciclo devolvem parte da ordem 2.
- Teste objetivo para o sintetizador: a 4.000 rpm constantes, esperar picos em 33,3 / 50 / 83,3 / 100 Hz e um vale em 66,7 Hz.

### Ruídos mecânicos

- Engrenamento da primária: `rpm / 60 x dentes do pinhão`. Sem o número de dentes a frequência exata é desconhecida.
- Corrente no pinhão: `rpm / (60 x 1,717 x marcha) x 16`. Exemplo em 6ª a 4.000 rpm: 639 Hz.
- A Honda apertou em 26% a folga das engrenagens do balanceiro dianteiro para manter o ruído sob controle sem as engrenagens tesoura, e afirma que o novo pistão reduz batida de saia [F5].
- Dono de CRF1000L2 (geração anterior) ouviu de outro que a moto é mecanicamente barulhenta [F12, trecho]. Não há confirmação para a 1100.
- Ventoinha: dono relata que liga com mais frequência do que em motos de colegas, para segurar o indicador em torno de 3 barras [F13, trecho; modelo exato não confirmado]. Há menção a ventoinhas no plural numa Adventure Sports DCT 2020. Temperatura de acionamento, rpm e nível sonoro: não encontrados.

## Limitador

- **Rotação exata na CRF1100L: não encontrada.** Faixa vermelha: 8.000 rpm [F8, trecho]. O gráfico da Honda também termina em 8.000 rpm [F5].
- Geração anterior (CRF1000L): a Cycle World situa o limitador logo acima de 8.000 rpm [F14, trecho]; um fórum fala em corte seco a 8.000 [F15, trecho].
- **Estimativa para o jogo**: corte entre 8.000 e 8.200 rpm, por analogia com a CRF1000L e porque a faixa vermelha é 8.000. Não é dado da Honda.
- Tipo de corte (combustível ou ignição), histerese e cadência: não encontrados. Deixar como parâmetros de ajuste por ouvido.
- O "limitador a 6.000 rpm" que aparece em um tópico de fórum é descrição de defeito, não especificação.

## Escape

Confirmado pela Honda:
- Silencioso com **uma entrada e duas saídas** [F4].
- Válvula de controle (ECV) no silencioso, logo depois da divisão do tubo principal, semelhante à da CBR1000RR [F2][F4].
- **Baixa rotação**: a válvula fecha o tubo maior; os gases saem só pelo menor, com som mais pulsado. **Alta rotação**: abre e os gases saem pelos dois [F4].
- Dois catalisadores compactos, com fluxo em redemoinho, aproximados da porta de escape [F4][F5].
- Sensores de mistura (LAF) nas extremidades a montante, um por cilindro [F4].
- Silencioso 85 mm mais perto do centro de gravidade que na geração anterior [F5].

Não encontrado: rpm de abertura da ECV (a Honda diz só "rotação mais alta"), curva de ângulo, comprimentos e diâmetros dos primários, do coletor e das ponteiras, volume do silencioso.

Pistas fracas, só para ordem de grandeza:
- Peças de reposição paralelas usam 48, 49 e 51 mm na região do coletor ou da ligação [F16, trecho]. Não são medidas da peça original.
- Teste da Visordown: nos modos mais esportivos a borboleta abre e o som cresce [F17]. Sugere que carga e modo também contam, não só a rotação.
- TopSpeed: discreta abaixo de 4.000 rpm, encorpada acima [F18].

**Estimativa para o jogo**: abertura progressiva da ECV entre cerca de 3.500 e 5.000 rpm, centrada nos 4.000 rpm da percepção do TopSpeed e antecipada com acelerador alto. É escolha de projeto, não medição.

Modelo sugerido: dois pulsos -> dois primários -> junção 2-1 -> catalisadores (perda e filtro passa-baixa) -> silencioso -> duas saídas, com o ganho da saída maior controlado pela ECV.

### Ruído homologado

| Versão | L-urban | L-wot | Fonte |
|---|---|---|---|
| Africa Twin 2023 **manual** | 73,5 dB(A) | 79,2 dB(A) | F2 |
| Africa Twin 2023 DCT | 73,6 | 79,4 | F2 |
| Adventure Sports 2023 manual | 73,2 | 78,9 | F1 |
| Africa Twin 2024 manual (comparação) | 75,1 | 80,1 | F3 |

São valores de passagem, sem rpm fixa. Ruído estacionário original (dB a X rpm): não encontrado. Referência de acessório: ponteira Akrapovič de 2023, 103,1 dB a 3.750 rpm segundo o fabricante [F19]; não é comparável à tabela acima, pois o método de medição é outro.

## Desaceleração

- Moto original com **DCT**: teste da Visordown descreve estouros do escape nas reduções; com o quickshifter opcional, a manual faz estouros parecidos ao subir e descer marcha [F20].
- Donos relatam que a válvula muda o som ao reduzir em descida e que ajuda no freio-motor [F21, trecho].
- Corte de combustível na desaceleração (rpm de entrada e de retorno): não encontrado.
- Escape esportivo: não encontrei relato técnico comparando pipocos com o original. A Akrapovič descreve mudança audível para um timbre mais cheio quando a rotação cai [F22, trecho; material de marketing].
- **Estimativa para o jogo**: original com estouros curtos, esparsos e baixos, sobretudo em redução e troca com quickshifter; nada de metralhadora contínua. Mais densidade e volume apenas se houver escape esportivo equipado.

## Diferenças para a CB500X

| | Africa Twin | CB500X | Fonte |
|---|---|---|---|
| Virabrequim | 270° | 180° | F2, F23, F24 |
| Intervalos | 270 / 450 | 180 / 540 | conta |
| Cilindrada | 1.084 cm³ | 471 cm³ | F2, F23 |
| Diâmetro x curso | 92,0 x 81,5 mm | 67,0 x 66,8 mm | F2, F23 |
| Potência | 75 kW a 7.500 | 35 kW a 8.600 (tabela; o texto diz 8.500) | F2, F23 |
| Torque | 105 Nm a 6.250 | 43 Nm a 6.500 (tabela; o texto diz 7.000) | F2, F23 |
| Ordem anulada | 2 | 1 | conta |
| Ordens fortes | 1,5 e 2,5 | 2 | conta |

- Razão longa/curta entre explosões: 1,67 na Africa Twin e 3,0 na CB500X. A primeira soa como galope parecido com V2 a 90°; a segunda, como par de batidas seguido de pausa longa (estimativa perceptiva a partir dos intervalos).
- Volume por cilindro 2,3 vezes maior (541,8 / 235,5): pulso mais longo e grave.
- Descrições da Africa Twin: som e sensação de V2 [F25]; borbulho agradável e rosnado encorpado [F17]; nota crua agradável, mas não especialmente marcante, segundo a MCN [F26, trecho].
- A Honda descreve a CB500X como de uivo áspero em alta [F24]. Na prática: CB500X mais aguda e lisa em cima; Africa Twin mais grave e compassada.

## Referências de escuta

Todas as URLs saíram de resultado de busca; título e canal foram conferidos nos metadados públicos do YouTube. **Não ouvi nenhum**: ausência de música ou fala vem só de título e descrição.

| # | Vídeo | Canal | O que mostra | Escape |
|---|---|---|---|---|
| 1 | [Honda Africa Twin CRF1100L - Solo sonido del motor - RAW on board](https://www.youtube.com/watch?v=mRPBSd3kFFI) | Caballero Motorista | 10:50, a bordo, curvas em ritmo tranquilo, só motor; **câmbio manual** | não informado no trecho lido |
| 2 | [Honda Africa Twin CRF1100 2021 Sunset - Raw Sound (POV)](https://www.youtube.com/watch?v=s7pJtUPhxuc) | François | 5:57, a bordo, 2021 standard com quickshifter | original |
| 3 | [HONDA AFRICA TWIN CRF1100L - RAW SOUND (POV) 4K](https://www.youtube.com/watch?v=feI_t0FOWR0) | letsrride | 6:59, a bordo | original |
| 4 | [Honda CRF 1100 L Africa Twin - Exhaust Sound with standard muffler](https://www.youtube.com/watch?v=ddb5wE3weCo) | Motorcycle Reviews | 0:44, som do escape | original |
| 5 | [HONDA AFRICA TWIN 2022 - STOCK EXHAUST SOUND](https://www.youtube.com/watch?v=-Cn5JbfjLVc) | Moto Addicted | 10:32, 2022 rodando | original |
| 6 | [Honda CRF1100L Africa Twin QUICKSHIFTER & AKRAPOVIC - RAW Onboard](https://www.youtube.com/watch?v=MUg2byuyoio) | Schaaf | 10:55, 2021, a bordo, trocas com quickshifter | Akrapovič |

Uso sugerido: 2 e 3 como alvo do som original em carga; 1 para cadência da manual em baixa; 4 para timbre externo; 6 para trocas e para uma variante esportiva.

## Lacunas

1. Rpm exata do limitador, tipo de corte e histerese na CRF1100L.
2. Rpm e curva de abertura da ECV.
3. Comprimentos e diâmetros dos primários, coletor e ponteiras; volume do silencioso.
4. Dentes da engrenagem primária.
5. Corte de combustível na desaceleração (rpm de entrada e de retorno).
6. Nível estacionário homologado em dB(A) e sua rpm.
7. Torque abaixo de 3.500 rpm.
8. Marcha lenta publicada especificamente para a 2020-2023 (só li a da série 2024+).
9. Diâmetro de válvulas e duração do comando.
10. Temperatura, rpm e ruído da ventoinha.

Melhor caminho para 1, 2, 4, 5, 8, 9 e 10: manual de serviço oficial da geração 2020-2023. As buscas terminaram quando o limite da sessão foi atingido, com as duas últimas (limitador/corte de combustível e rpm da ECV) sem executar; essas duas lacunas ainda podem ter resposta na web.

## Fontes

- F1. Honda News EU, 23YM CRF1100L Africa Twin Adventure Sports: https://hondanews.eu/gb/en/motorcycles/media/pressreleases/408784/23ym-crf1100l-africa-twin-adventure-sports
- F2. Padgetts (concessionária, reproduz o texto Honda 23YM Africa Twin): https://www.padgettsmotorcycles.com/honda/23ym-crf1100l-africa-twin/
- F3. Honda News EU, 24YM CRF1100L Africa Twin: https://hondanews.eu/eu/en/motorcycles/media/pressreleases/451543/24ym-crf1100l-africa-twin
- F4. Honda News US, 2020 Features & Benefits: https://hondanews.com/en-US/releases/release-19c0ab426cedc9ace6bbf400530013be-2020-honda-crf1100l-africa-twin-features-benefits
- F5. Honda R&D Technical Review, out. 2020, "Development of 2020 CRF1100L Africa Twin": https://global.honda/en/technical-review/PDF/032-2/32-2_17e.pdf
- F6. Honda África do Sul, The 2020 CRF1100L Africa Twin: https://www.honda.co.za/news/the-2020-crf1100l-africa-twin-2
- F7. Honda News US, 2020 Specifications: https://hondanews.com/en-US/releases/release-19c0ab426cedc9ace6bbf40053003883-2020-honda-africa-twin-specifications
- F8. Rider Magazine, teste de 2020 (trecho): https://ridermagazine.com/2020/07/27/2020-honda-africa-twin-crf1100l-adventure-sports-es-road-test-review/
- F9. Africa Twin Forum, Stock Dyno Run (trecho): https://www.africatwinforum.com/threads/stock-dyno-run.40018/
- F10. Manual do proprietário Honda on-line, CRF1100A/D, especificações: https://webom.hondamotopub.com/webom/HMEE/MLN241/html/GSP002001.html
- F11. BikeBros, catálogo 8BL-SD10, jan. 2022 (trecho): https://bikebros.co.jp/catalog/1/999_115/15982/
- F12. Africa Twin Forum, CRF1000L2 engine noise (trecho): https://www.africatwinforum.com/threads/crf1000l2-engine-noise.43774/
- F13. Africa Twin Forum, tópicos sobre ventoinha (trecho; o resumo não separa qual deles traz o relato): https://www.africatwinforum.com/threads/2017-dct-radiator-fan-operation.38196/ e https://www.africatwinforum.com/threads/left-side-rad-fan.38447/
- F14. Cycle World, CRF1000L, set. 2016 (trecho): https://magazine.cycleworld.com/article/2016/9/1/honda-crf-1000l-africa-twin
- F15. Africa Twin Forum, dinamômetro da CRF1000L 2016 (trecho): https://www.africatwinforum.com/forum/97-crf1000l-africa-twin-news/8034-16-honda-crf1000l-africa-twin-dyno-chart-here.html
- F16. Anúncios de peças paralelas (trecho): https://www.ebay.com/itm/196929798644 , https://www.ebay.com/itm/358147016316 , https://www.ebay.com/p/28041443122
- F17. Visordown, Adventure Sports 2022: https://www.visordown.com/reviews/road-test/honda-africa-twin-adventure-sports-2022-adventure-motorcycle-review
- F18. TopSpeed, Best Sounding Motorcycles: https://www.topspeed.com/best-sounding-motorcycles-you-can-buy-today/
- F19. Akrapovič, CRF1100L 2023: https://www.akrapovic.com/en/moto/product/21172/Honda/CRF1100L-Africa-Twin/2023?brandId=30&modelId=1105&yearId=7029
- F20. Visordown, Adventure Sports, primeira avaliação: https://www.visordown.com/reviews/first-ride/honda-crf1100l-africa-twin-adventure-sports-first-ride-review
- F21. Africa Twin Forum, CRF1100 exhaust butterfly valve (trecho): https://www.africatwinforum.com/threads/crf1100-exhaust-butterfly-valve-and-engine-breaking.45335/
- F22. ADV Pulse, Akrapovič Ti Slip-On (trecho): https://www.advpulse.com/adv-news/akrapovic-titani-slip-on-honda-crf1100l-africa-twin/
- F23. Honda News EU, 21YM CB500X: https://hondanews.eu/gb/en/motorcycles/media/pressreleases/306387/21ym-honda-cb500x
- F24. Honda News US, 2023 CB500X Features & Benefits: https://hondanews.com/en-US/powersports/releases/release-4e58b4e0fcd795affa5685a66a17ee2a-2023-honda-cb500x-features-benefits
- F25. ADV Pulse, avaliação da CRF1100L: https://www.advpulse.com/adv-news/honda-crf1100l-africa-twin-review/
- F26. MCN, CRF1100L 2020-on (trecho): https://www.motorcyclenews.com/bike-reviews/honda/crf1100l-africa-twin/2020/
